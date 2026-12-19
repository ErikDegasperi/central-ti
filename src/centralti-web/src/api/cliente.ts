import { CabecalhoCsrf, Rotas } from './contratos';

/** Recusa da API (ProblemDetails): mensagem para mostrar e, se houver, os erros por campo. */
export class ErroDaApi extends Error {
  readonly status: number;
  readonly erros: Readonly<Record<string, readonly string[]>>;

  constructor(status: number, mensagem: string, erros: Record<string, string[]> = {}) {
    super(mensagem);
    this.name = 'ErroDaApi';
    this.status = status;
    this.erros = erros;
  }

  /** A primeira mensagem do campo, se houver. */
  erroDo(campo: string): string | undefined {
    return this.erros[campo]?.[0];
  }
}

/**
 * O servidor não respondeu (rede caída, servidor fora do ar). Numa ação, o resultado é desconhecido: a tela consulta
 * o estado atual em vez de reenviar às cegas (RN-48).
 */
export class ErroDeRede extends Error {
  constructor() {
    super('Sem resposta do servidor. Verifique a conexão.');
    this.name = 'ErroDeRede';
  }
}

export type Buscar = (rota: string, opcoes: RequestInit) => Promise<Response>;

export interface ClienteDaApi {
  get<T>(rota: string): Promise<T>;
  post<T>(rota: string, corpo?: unknown): Promise<T>;
  put<T>(rota: string, corpo: unknown): Promise<T>;
}

interface ProblemDetails {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

/**
 * Cliente da API, na mesma origem (o cookie de sessão vai junto). Antes de cada ação (POST/PUT), busca um token
 * anti-CSRF novo: ele vale para o usuário da sessão e muda ao entrar e ao sair, então nunca fica velho.
 * Uma resposta 401 fora do login significa sessão encerrada: `aoPerderSessao` é chamado.
 */
export function criarCliente(buscar: Buscar, aoPerderSessao: () => void = () => {}): ClienteDaApi {
  async function enviar(rota: string, opcoes: RequestInit): Promise<Response> {
    try {
      return await buscar(rota, { credentials: 'same-origin', ...opcoes });
    } catch {
      throw new ErroDeRede();
    }
  }

  async function pedir<T>(metodo: 'GET' | 'POST' | 'PUT', rota: string, corpo?: unknown): Promise<T> {
    const cabecalhos: Record<string, string> = { Accept: 'application/json' };
    let conteudo: string | undefined;
    if (metodo !== 'GET') {
      cabecalhos[CabecalhoCsrf] = await obterToken();
      cabecalhos['Content-Type'] = 'application/json';
      conteudo = JSON.stringify(corpo ?? {});
    }

    const resposta = await enviar(rota, { method: metodo, headers: cabecalhos, body: conteudo });
    if (resposta.status === 401 && rota !== Rotas.entrar && rota !== Rotas.sessao) {
      aoPerderSessao();
    }

    if (!resposta.ok) {
      throw await lerErro(resposta);
    }

    return resposta.status === 204 ? (undefined as T) : ((await resposta.json()) as T);
  }

  async function obterToken(): Promise<string> {
    const resposta = await enviar(Rotas.csrf, { method: 'GET', headers: { Accept: 'application/json' } });
    if (!resposta.ok) {
      throw await lerErro(resposta);
    }

    return ((await resposta.json()) as { token: string }).token;
  }

  return {
    get: (rota) => pedir('GET', rota),
    post: (rota, corpo) => pedir('POST', rota, corpo),
    put: (rota, corpo) => pedir('PUT', rota, corpo),
  };
}

async function lerErro(resposta: Response): Promise<ErroDaApi> {
  let problema: ProblemDetails = {};
  try {
    problema = (await resposta.json()) as ProblemDetails;
  } catch {
    // resposta sem corpo JSON
  }

  const mensagem = problema.detail ?? problema.title ?? mensagemPadrao(resposta.status);
  return new ErroDaApi(resposta.status, mensagem, problema.errors ?? {});
}

function mensagemPadrao(status: number): string {
  switch (status) {
    case 400:
      return 'Confira os dados informados.';
    case 401:
      return 'Sessão encerrada. Entre novamente.';
    case 403:
      return 'Sem permissão para esta ação.';
    case 404:
      return 'Não encontrado.';
    default:
      return `O servidor não conseguiu atender ao pedido (código ${status}).`;
  }
}

/** Uma chave nova por clique (RN-14): a mesma ação reenviada com ela é aplicada uma vez só. */
export function novaChaveDeIdempotencia(): string {
  return crypto.randomUUID();
}
