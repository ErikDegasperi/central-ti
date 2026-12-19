import { describe, expect, it } from 'vitest';
import { criarCliente, ErroDaApi, ErroDeRede, type Buscar } from './cliente';
import { CabecalhoCsrf, Rotas } from './contratos';

interface Pedido {
  rota: string;
  metodo: string;
  cabecalhos: Record<string, string>;
  corpo: string | undefined;
}

/** Um servidor de mentira: responde pela rota e guarda os pedidos recebidos. */
function servidor(respostas: Record<string, () => Response>) {
  const pedidos: Pedido[] = [];
  let tokens = 0;
  const buscar: Buscar = async (rota, opcoes) => {
    pedidos.push({
      rota,
      metodo: opcoes.method ?? 'GET',
      cabecalhos: { ...(opcoes.headers as Record<string, string>) },
      corpo: opcoes.body as string | undefined,
    });
    if (rota === Rotas.csrf) {
      tokens++;
      return json(200, { token: `token-${tokens}` });
    }

    const resposta = respostas[rota];
    if (!resposta) {
      throw new TypeError('Failed to fetch');
    }

    return resposta();
  };
  return { buscar, pedidos };
}

const json = (status: number, corpo: unknown) =>
  new Response(JSON.stringify(corpo), { status, headers: { 'Content-Type': 'application/json' } });

describe('criarCliente', () => {
  it('leitura não leva token; cada ação busca um token anti-CSRF novo antes', async () => {
    const { buscar, pedidos } = servidor({
      [Rotas.fila]: () => json(200, { aguardando: [], emAtendimento: [] }),
      [Rotas.assumir(1)]: () => json(200, { numero: 1 }),
    });
    const api = criarCliente(buscar);

    await api.get(Rotas.fila);
    await api.post(Rotas.assumir(1));
    await api.post(Rotas.assumir(1), { chaveIdempotencia: 'k' });

    expect(pedidos.map((p) => `${p.metodo} ${p.rota}`)).toEqual([
      `GET ${Rotas.fila}`,
      `GET ${Rotas.csrf}`,
      `POST ${Rotas.assumir(1)}`,
      `GET ${Rotas.csrf}`,
      `POST ${Rotas.assumir(1)}`,
    ]);
    expect(pedidos[0].cabecalhos[CabecalhoCsrf]).toBeUndefined();
    expect(pedidos[2].cabecalhos[CabecalhoCsrf]).toBe('token-1');
    expect(pedidos[4].cabecalhos[CabecalhoCsrf]).toBe('token-2');
    // POST sem corpo vai como JSON vazio (a API recusa outro tipo de conteúdo).
    expect([pedidos[2].corpo, pedidos[2].cabecalhos['Content-Type']]).toEqual(['{}', 'application/json']);
    expect(pedidos[4].corpo).toBe('{"chaveIdempotencia":"k"}');
  });

  it('recusa da API vira ErroDaApi com a mensagem e os erros por campo', async () => {
    const { buscar } = servidor({
      [Rotas.demandas]: () =>
        json(400, { title: 'Dados inválidos.', errors: { titulo: ['Informe o título.'], empresa: ['Informe a empresa.'] } }),
      [Rotas.assumir(2)]: () => json(409, { title: 'Operação recusada', detail: 'Esta demanda já foi assumida por Ana.' }),
    });
    const api = criarCliente(buscar);

    const invalido = await api.post(Rotas.demandas, {}).catch((e: unknown) => e);
    const conflito = await api.post(Rotas.assumir(2)).catch((e: unknown) => e);

    expect(invalido).toBeInstanceOf(ErroDaApi);
    expect((invalido as ErroDaApi).erroDo('titulo')).toBe('Informe o título.');
    expect((invalido as ErroDaApi).erroDo('empresa')).toBe('Informe a empresa.');
    expect((conflito as ErroDaApi).status).toBe(409);
    expect((conflito as ErroDaApi).message).toBe('Esta demanda já foi assumida por Ana.');
  });

  it('servidor sem resposta vira ErroDeRede (a tela consulta o estado, não reenvia às cegas)', async () => {
    const { buscar } = servidor({ [Rotas.csrf]: () => json(200, { token: 't' }) });
    const api = criarCliente(buscar);

    await expect(api.post(Rotas.concluir(3), { versao: 2 })).rejects.toBeInstanceOf(ErroDeRede);
  });

  it('401 numa rota comum avisa que a sessão acabou; no login e na consulta da sessão, não', async () => {
    const { buscar } = servidor({
      [Rotas.fila]: () => json(401, { title: 'Não autenticado' }),
      [Rotas.sessao]: () => json(401, {}),
      [Rotas.entrar]: () => json(401, { detail: 'Login ou senha inválidos.' }),
    });
    let perdas = 0;
    const api = criarCliente(buscar, () => perdas++);

    await api.get(Rotas.sessao).catch(() => undefined);
    const login = await api.post(Rotas.entrar, { login: 'x', senha: 'y' }).catch((e: unknown) => e);
    expect(perdas).toBe(0);
    expect((login as ErroDaApi).message).toBe('Login ou senha inválidos.');

    await api.get(Rotas.fila).catch(() => undefined);
    expect(perdas).toBe(1);
  });

  it('resposta 204 não tem corpo', async () => {
    const { buscar } = servidor({ [Rotas.sair]: () => new Response(null, { status: 204 }) });
    await expect(criarCliente(buscar).post(Rotas.sair)).resolves.toBeUndefined();
  });
});
