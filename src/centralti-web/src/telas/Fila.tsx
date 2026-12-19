import { useEffect, useMemo, useState, type DragEvent, type HTMLAttributes, type ReactNode } from 'react';
import { Link, useNavigate } from 'react-router';
import { ErroDaApi, ErroDeRede } from '../api/cliente';
import { Rotas, type Demanda, type Fila as DadosDaFila, type PaginaDeEncerradas } from '../api/contratos';
import {
  DialogoDaAcao,
  enviarAcao,
  pedeDialogo,
  type AcaoComDialogo,
  type DadosDaAcao,
} from '../comum/AcoesDaDemanda';
import {
  abrirAoClicar,
  CabecalhoDaTela,
  Carregando,
  EstadoVazio,
  Icone,
  Mensagem,
  useArrasteDoCartao,
  type NomeDoIcone,
  type TipoDeMensagem,
} from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import type { Acao } from '../regras/acoes';
import { acaoDoArraste, inicioDeHoje, podeArrastar, type Destino } from '../regras/quadro';
import { diferencaDoServidor, esperaLonga, rotuloDaEspera } from '../regras/espera';
import { formatarHora } from '../regras/textos';
import { formatarValor } from '../regras/valor';
import { useSessaoAberta } from '../sessao/Sessao';
import { useAoMudarDemanda } from '../tempoReal/TempoReal';

/**
 * A fila como quadro (RN-38; quadro com arrastar e soltar desde 26/10/2026): Aguardando atendimento e Em atendimento,
 * por ordem de chegada, e as concluídas de hoje, atualizadas sozinhas a cada mudança. Arrastar um cartão é o atalho dos
 * botões: para Em atendimento, assume; de volta para Aguardando, devolve; para Concluídas, conclui (com o valor e como
 * foi resolvido); para a lixeira, cancela (o histórico fica). O primeiro aceite que o servidor confirmar vence (RN-22).
 */
export function Fila() {
  const { api, sessao } = useSessaoAberta();
  const navegar = useNavigate();
  const fila = useCarregar(() => api.get<DadosDaFila>(Rotas.fila), [api]);
  const concluidasHoje = useCarregar(
    () => api.get<PaginaDeEncerradas>(`${Rotas.encerradas}?status=Concluida&de=${encodeURIComponent(inicioDeHoje())}`),
    [api],
  );
  const [soAsMinhas, setSoAsMinhas] = useState(false);
  const [executando, setExecutando] = useState<number>();
  const [mensagem, setMensagem] = useState<{ tipo: TipoDeMensagem; texto: string; numero?: number; feito?: Acao }>();
  const [arrastando, setArrastando] = useState<Demanda>();
  const [alvo, setAlvo] = useState<Destino>();
  const [dialogo, setDialogo] = useState<{ demanda: Demanda; acao: AcaoComDialogo }>();
  const [erroDoDialogo, setErroDoDialogo] = useState<ErroDaApi>();
  const recarregar = () => Promise.all([fila.recarregar(), concluidasHoje.recarregar()]);
  useAoMudarDemanda(() => void recarregar());
  const agoraDoServidor = useRelogioDoServidor(fila.dados?.agora);

  async function executar(demanda: Demanda, acao: Acao, dados?: DadosDaAcao, abrirDepois = false) {
    setExecutando(demanda.numero);
    setMensagem(undefined);
    setErroDoDialogo(undefined);
    try {
      await enviarAcao(api, demanda, acao, dados);
      setDialogo(undefined);
      if (abrirDepois) {
        navegar(`/demandas/${demanda.numero}`);
        return;
      }

      setMensagem({ tipo: 'sucesso', texto: '', feito: acao, numero: demanda.numero });
    } catch (erro) {
      if (erro instanceof ErroDaApi && erro.status === 400 && dialogo) {
        setErroDoDialogo(erro); // erro num campo: o diálogo continua aberto
        return;
      }

      setDialogo(undefined);
      setMensagem({
        tipo: 'erro',
        numero: demanda.numero,
        texto:
          erro instanceof ErroDeRede
            ? 'Sem resposta do servidor. O quadro foi atualizado: confira o estado da demanda antes de tentar de novo.'
            : erro instanceof ErroDaApi
              ? erro.message
              : String(erro),
      });
    } finally {
      setExecutando(undefined);
      await recarregar();
    }
  }

  function soltar(destino: Destino) {
    const demanda = arrastando;
    setArrastando(undefined);
    setAlvo(undefined);
    const acao = demanda && acaoDoArraste(sessao, demanda, destino);
    if (!demanda || !acao) {
      return;
    }

    if (pedeDialogo(acao)) {
      setErroDoDialogo(undefined);
      setDialogo({ demanda, acao });
    } else {
      void executar(demanda, acao);
    }
  }

  /** O que cada coluna faz enquanto um cartão é arrastado: aceita (destaca) ou não. */
  const zona = (destino: Destino) => {
    const aceita = arrastando !== undefined && acaoDoArraste(sessao, arrastando, destino) !== undefined;
    return {
      aceita,
      alvo: aceita && alvo === destino,
      apagada: arrastando !== undefined && !aceita,
      eventos: {
        onDragOver: (evento: DragEvent) => {
          if (aceita) {
            evento.preventDefault(); // permite soltar aqui
            evento.dataTransfer.dropEffect = 'move';
            setAlvo(destino);
          }
        },
        onDragLeave: (evento: DragEvent) => {
          if (!evento.currentTarget.contains(evento.relatedTarget as Node | null)) {
            setAlvo((atual) => (atual === destino ? undefined : atual));
          }
        },
        onDrop: (evento: DragEvent) => {
          evento.preventDefault();
          soltar(destino);
        },
      },
    };
  };

  if (fila.carregando) {
    return <Carregando />;
  }

  if (!fila.dados) {
    return <Mensagem tipo="erro">Não foi possível carregar a fila: {fila.erro?.message}</Mensagem>;
  }

  const { aguardando, emAtendimento } = fila.dados;
  const atende = sessao.permissoes.atender;
  const comigo = emAtendimento.filter((d) => d.responsavel?.id === sessao.id).length;
  const emAtendimentoVisiveis = soAsMinhas ? emAtendimento.filter((d) => d.responsavel?.id === sessao.id) : emAtendimento;
  const concluidas = concluidasHoje.dados?.demandas ?? [];
  const lixeira = zona('lixeira');
  const cartao = (demanda: Demanda, acoes?: ReactNode) => (
    <CartaoDaDemanda
      key={demanda.numero}
      demanda={demanda}
      agoraDoServidor={agoraDoServidor}
      arrastavel={executando === undefined && podeArrastar(sessao, demanda)}
      arrastando={arrastando?.numero === demanda.numero}
      aoComecar={() => setArrastando(demanda)}
      aoTerminar={() => {
        setArrastando(undefined);
        setAlvo(undefined);
      }}
    >
      {acoes}
    </CartaoDaDemanda>
  );

  return (
    <>
      <CabecalhoDaTela titulo="Fila" dica={dicaDoQuadro(atende, sessao.permissoes.devolverOuCancelar)}>
        <ul className="resumo-da-fila" aria-label="Resumo da fila">
          <li className="resumo resumo--aguardando">
            <strong>{aguardando.length}</strong> aguardando atendimento
          </li>
          <li className="resumo resumo--em-atendimento">
            <strong>{emAtendimento.length}</strong> em atendimento
          </li>
          {atende && (
            <li className="resumo resumo--sua">
              <strong>{comigo}</strong> com você
            </li>
          )}
        </ul>
      </CabecalhoDaTela>

      {fila.erro && <Mensagem tipo="erro">Não foi possível atualizar a fila: {fila.erro.message}</Mensagem>}
      {mensagem && (
        <Mensagem tipo={mensagem.tipo} aoFechar={() => setMensagem(undefined)}>
          {mensagem.feito !== undefined && mensagem.numero !== undefined ? (
            <>
              {FeitoNoQuadro[mensagem.feito][0]}
              <Link to={`/demandas/${mensagem.numero}`}>#{mensagem.numero}</Link>
              {FeitoNoQuadro[mensagem.feito][1]}
            </>
          ) : (
            <>
              {mensagem.numero !== undefined && <Link to={`/demandas/${mensagem.numero}`}>#{mensagem.numero}</Link>}
              {mensagem.numero !== undefined && ': '}
              {mensagem.texto}
            </>
          )}
        </Mensagem>
      )}

      <div className={`quadro${arrastando ? ' quadro--arrastando' : ''}`}>
        <Coluna titulo="Aguardando atendimento" contador={aguardando.length} classeDoContador="aguardando" {...zona('aguardando')}>
          {aguardando.length === 0 ? (
            <EstadoVazio>Nenhuma demanda aguardando atendimento.</EstadoVazio>
          ) : (
            <ul className="lista-de-demandas">
              {aguardando.map((demanda) =>
                cartao(
                  demanda,
                  atende && (
                    <button
                      type="button"
                      className="botao botao--primario botao--pequeno"
                      disabled={executando !== undefined}
                      onClick={() => void executar(demanda, 'assumir', undefined, true)}
                    >
                      {executando === demanda.numero ? 'Assumindo…' : 'Assumir'}
                    </button>
                  ),
                ),
              )}
            </ul>
          )}
        </Coluna>

        <Coluna
          titulo="Em atendimento"
          contador={emAtendimento.length}
          classeDoContador="em-atendimento"
          {...zona('emAtendimento')}
          extra={
            atende && (
              <label className="alternador">
                <input type="checkbox" checked={soAsMinhas} onChange={(e) => setSoAsMinhas(e.target.checked)} /> Só as minhas
              </label>
            )
          }
        >
          {emAtendimentoVisiveis.length === 0 ? (
            <EstadoVazio>{soAsMinhas ? 'Nenhuma demanda com você.' : 'Nenhuma demanda em atendimento.'}</EstadoVazio>
          ) : (
            <ul className="lista-de-demandas">
              {emAtendimentoVisiveis.map((demanda) =>
                cartao(demanda, demanda.responsavel?.id === sessao.id && <span className="etiqueta etiqueta--sua">com você</span>),
              )}
            </ul>
          )}
        </Coluna>

        <Coluna titulo="Concluídas hoje" contador={concluidasHoje.dados?.total ?? 0} classeDoContador="concluida" {...zona('concluidas')}>
          {concluidas.length === 0 ? (
            <EstadoVazio>Nenhuma demanda concluída hoje.</EstadoVazio>
          ) : (
            <ul className="lista-de-demandas">
              {concluidas.map((demanda) => (
                <li
                  key={demanda.numero}
                  className="linha-da-demanda linha-da-demanda--encerrada linha-da-demanda--clicavel"
                  onClick={(evento) => abrirAoClicar(evento, demanda.numero, navegar)}
                >
                  <div className="linha-da-demanda__principal">
                    <Link to={`/demandas/${demanda.numero}`} className="linha-da-demanda__titulo">
                      <span className="numero">#{demanda.numero}</span> {demanda.titulo}
                    </Link>
                    <p className="linha-da-demanda__detalhe texto-suave">
                      {demanda.encerradaEm && `Às ${formatarHora(demanda.encerradaEm)}`}
                      {demanda.responsavel && ` · ${demanda.responsavel.nome}`}
                      {demanda.valor !== null && ` · ${formatarValor(demanda.valor)}`}
                    </p>
                  </div>
                </li>
              ))}
            </ul>
          )}
          {(concluidasHoje.dados?.total ?? 0) > concluidas.length && (
            <p className="coluna-do-quadro__rodape">
              <Link to="/encerradas?status=Concluida">Ver todas as concluídas</Link>
            </p>
          )}
        </Coluna>
      </div>

      {arrastando && sessao.permissoes.devolverOuCancelar && (
        <div
          className={`lixeira${lixeira.aceita ? ' lixeira--ativa' : ''}${lixeira.alvo ? ' lixeira--alvo' : ''}`}
          {...lixeira.eventos}
          role="region"
          aria-label="Lixeira: solte aqui para cancelar a demanda"
        >
          <Icone nome="lixeira" /> {lixeira.aceita ? 'Solte aqui para cancelar a demanda' : 'Esta demanda não pode ser cancelada'}
        </div>
      )}

      {dialogo && (
        <DialogoDaAcao
          demanda={dialogo.demanda}
          acao={dialogo.acao}
          enviando={executando !== undefined}
          erro={erroDoDialogo}
          aoConfirmar={(dados) => void executar(dialogo.demanda, dialogo.acao, dados)}
          aoFechar={() => setDialogo(undefined)}
        />
      )}
    </>
  );
}

/** O que o quadro diz depois que o servidor confirmou: o texto antes e depois do número (que vira o link). */
const FeitoNoQuadro: Record<Acao, [string, string]> = {
  assumir: ['Você assumiu a demanda ', '.'],
  naoPegar: ['Registrado: você não vai pegar a demanda ', '. Os alertas dela continuam.'],
  lembrarEm1Hora: ['Os alertas da demanda ', ' voltam para você daqui a 1 hora.'],
  concluir: ['Demanda ', ' concluída.'],
  devolver: ['Demanda ', ' devolvida à fila: os atendentes livres foram alertados.'],
  cancelar: ['Demanda ', ' cancelada.'],
};

/** O que o (!) do título explica: clicar abre a demanda; arrastar faz o mesmo que os botões, conforme o perfil. */
function dicaDoQuadro(atende: boolean, devolveECancela: boolean): string {
  const inicio = 'A fila se atualiza sozinha. Clique num cartão para abrir a demanda, ou arraste-o: ';
  if (atende && devolveECancela) {
    return `${inicio}para Em atendimento (assumir), para Concluídas (concluir), de volta para Aguardando (devolver) ou para a lixeira (cancelar).`;
  }

  if (atende) {
    return `${inicio}para Em atendimento (assumir) e, as suas, para Concluídas (concluir). Demanda aguardando há 15 minutos ou mais fica destacada.`;
  }

  return `${inicio}para Concluídas (concluir), de volta para Aguardando (devolver) ou para a lixeira (cancelar). Demanda aguardando há 15 minutos ou mais fica destacada.`;
}

/** O símbolo de cada coluna, no cabeçalho, com a cor do estado (desde 26/10/2026, no lugar das faixas coloridas). */
const IconeDaColuna: Record<string, NomeDoIcone> = {
  aguardando: 'relogio',
  'em-atendimento': 'assumida',
  concluida: 'concluida',
};

function Coluna({
  titulo,
  contador,
  classeDoContador,
  aceita,
  alvo,
  apagada,
  eventos,
  extra,
  children,
}: {
  titulo: string;
  contador: number;
  classeDoContador: string;
  aceita: boolean;
  alvo: boolean;
  apagada: boolean;
  eventos: Pick<HTMLAttributes<HTMLElement>, 'onDragOver' | 'onDragLeave' | 'onDrop'>;
  extra?: ReactNode;
  children: ReactNode;
}) {
  const classes = ['cartao', 'coluna-do-quadro', aceita && 'coluna-do-quadro--aceita', alvo && 'coluna-do-quadro--alvo', apagada && 'coluna-do-quadro--apagada']
    .filter(Boolean)
    .join(' ');
  return (
    <section className={classes} aria-label={titulo} {...eventos}>
      <header className="cartao__cabecalho">
        <span className={`simbolo-do-estado simbolo-do-estado--${classeDoContador}`} aria-hidden="true">
          <Icone nome={IconeDaColuna[classeDoContador]} />
        </span>
        <h2>{titulo}</h2>
        <span className={`contador contador--${classeDoContador}`}>{contador}</span>
        {extra}
      </header>
      {children}
    </section>
  );
}

/**
 * O horário do servidor, avançando a cada 30 segundos (19/12/2026): a fila traz o `agora` do servidor, e a diferença
 * para o relógio do PC é guardada a cada carga (RN-07: o relógio do PC pode estar errado).
 */
function useRelogioDoServidor(agoraNaResposta: string | null | undefined): number {
  const diferenca = useMemo(() => (agoraNaResposta ? diferencaDoServidor(agoraNaResposta, Date.now()) : 0), [agoraNaResposta]);
  const [agoraDoPc, setAgoraDoPc] = useState(() => Date.now());
  useEffect(() => {
    const intervalo = window.setInterval(() => setAgoraDoPc(Date.now()), 30_000);
    return () => window.clearInterval(intervalo);
  }, []);
  useEffect(() => setAgoraDoPc(Date.now()), [agoraNaResposta]);
  return agoraDoPc + diferenca;
}

function CartaoDaDemanda({
  demanda,
  agoraDoServidor,
  arrastavel,
  arrastando,
  aoComecar,
  aoTerminar,
  children,
}: {
  demanda: Demanda;
  agoraDoServidor: number;
  arrastavel: boolean;
  arrastando: boolean;
  aoComecar: () => void;
  aoTerminar: () => void;
  children?: ReactNode;
}) {
  const navegar = useNavigate();
  const arraste = useArrasteDoCartao();
  // Aguardando: desde a abertura (é quanto o solicitante espera, mesmo que a demanda tenha sido devolvida); em atendimento:
  // desde que foi assumida.
  const aguardando = demanda.status === 'AguardandoAtendimento';
  const desde = aguardando ? demanda.criadaEm : (demanda.assumidaEm ?? demanda.criadaEm);
  const longa = aguardando && esperaLonga(desde, agoraDoServidor);
  // O local saiu do formulário (19/12/2026); o de demandas antigas continua aparecendo.
  const ondeEComo = [demanda.local, demanda.contato].filter((texto): texto is string => !!texto);
  return (
    <li
      onPointerDown={arraste.onPointerDown}
      className={`linha-da-demanda linha-da-demanda--clicavel${arrastavel ? ' linha-da-demanda--arrastavel' : ''}${arrastando ? ' linha-da-demanda--arrastando' : ''}${longa ? ' linha-da-demanda--esperando-muito' : ''}`}
      onClick={(evento) => abrirAoClicar(evento, demanda.numero, navegar)}
      draggable={arrastavel}
      title={arrastavel ? 'Clique para abrir; arraste para outra coluna' : 'Clique para abrir'}
      onDragStart={(evento) => {
        if (!arraste.pode(evento)) {
          return;
        }

        evento.dataTransfer.setData('text/plain', `#${demanda.numero} ${demanda.titulo}`);
        evento.dataTransfer.effectAllowed = 'move';
        aoComecar();
      }}
      onDragEnd={aoTerminar}
    >
      <div className="linha-da-demanda__principal">
        <Link to={`/demandas/${demanda.numero}`} className="linha-da-demanda__titulo" draggable={false}>
          <span className="numero">#{demanda.numero}</span> {demanda.titulo}
        </Link>
        <p className="linha-da-demanda__detalhe">
          {demanda.empresa} · {demanda.solicitante}
        </p>
        {ondeEComo.length > 0 && (
          <p className="linha-da-demanda__detalhe linha-da-demanda__onde">
            <Icone nome="telefone" />
            {ondeEComo.join(' · ')}
          </p>
        )}
        <p className={`linha-da-demanda__detalhe linha-da-demanda__espera${longa ? ' linha-da-demanda__espera--longa' : ''}`}>
          <Icone nome="relogio" />
          {demanda.responsavel ? `Com ${demanda.responsavel.nome} ` : 'Aguardando '}
          {rotuloDaEspera(desde, agoraDoServidor)}
        </p>
      </div>
      {children && <div className="linha-da-demanda__acoes">{children}</div>}
    </li>
  );
}
