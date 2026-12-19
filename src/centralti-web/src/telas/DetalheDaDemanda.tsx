import { useState, type ReactNode } from 'react';
import { Link, useLocation, useNavigate, useParams } from 'react-router';
import { ErroDaApi, ErroDeRede } from '../api/cliente';
import { Rotas, type Demanda, type EventoDaDemanda } from '../api/contratos';
import {
  DescricaoDasAcoes,
  DialogoDaAcao,
  enviarAcao,
  pedeDialogo,
  type AcaoComDialogo,
  type DadosDaAcao,
} from '../comum/AcoesDaDemanda';
import { Carregando, Dica, Icone, Mensagem, SeloDeStatus, type NomeDoIcone, type TipoDeMensagem } from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import { acoesPermitidas, podeCorrigir, type Acao } from '../regras/acoes';
import { RotuloDaEtapa } from '../regras/cobranca';
import { formatarDuracao, minutosEntre } from '../regras/espera';
import { agruparEventos, descreverAlteracao, eRespostaAoAlerta, tituloDoEvento } from '../regras/linhaDoTempo';
import { formatarHora, formatarHorario, RotuloDoPerfil } from '../regras/textos';
import { formatarValor } from '../regras/valor';
import { useSessaoAberta } from '../sessao/Sessao';
import { useAoMudarDemanda } from '../tempoReal/TempoReal';
import { CorrigirDemanda } from './NovaDemanda';

/**
 * Detalhe da demanda (WEB-04): os dados, a linha do tempo (RN-42) e os botões do perfil (WEB-03). Cada ação manda uma
 * chave de idempotência nova e, quando pedida, a versão que está na tela: se a demanda mudou nesse meio-tempo, o
 * servidor recusa (409), a tela mostra o motivo e se atualiza. Encerrada, ela abre com o resumo do encerramento
 * (19/12/2026): quem encerrou e quando, os tempos, o valor, a cobrança e como foi resolvida (ou o motivo do cancelamento).
 */
export function DetalheDaDemanda() {
  const numero = Number(useParams().numero);
  const { api, sessao } = useSessaoAberta();
  const demanda = useCarregar(() => api.get<Demanda>(Rotas.demanda(numero)), [api, numero]);
  const historico = useCarregar(() => api.get<EventoDaDemanda[]>(Rotas.historico(numero)), [api, numero]);
  const [mensagem, setMensagem] = useState<{ tipo: TipoDeMensagem; texto: string }>();
  const [executando, setExecutando] = useState<Acao>();
  const [dialogo, setDialogo] = useState<AcaoComDialogo>();
  const [erroDoDialogo, setErroDoDialogo] = useState<ErroDaApi>();
  const [corrigindo, setCorrigindo] = useState(false);

  const recarregar = () => Promise.all([demanda.recarregar(), historico.recarregar()]);
  useAoMudarDemanda(() => void recarregar(), numero);

  if (demanda.carregando) {
    return <Carregando />;
  }

  if (!demanda.dados) {
    const naoExiste = demanda.erro instanceof ErroDaApi && demanda.erro.status === 404;
    return (
      <>
        <Voltar />
        <Mensagem tipo="erro">{naoExiste ? `A demanda #${numero} não existe.` : `Não foi possível carregar: ${demanda.erro?.message}`}</Mensagem>
      </>
    );
  }

  const atual = demanda.dados;
  const acoes = acoesPermitidas(sessao, atual);

  async function executar(acao: Acao, dados?: DadosDaAcao) {
    setExecutando(acao);
    setMensagem(undefined);
    setErroDoDialogo(undefined);
    try {
      await enviarAcao(api, atual, acao, dados);
      setMensagem({ tipo: 'sucesso', texto: DescricaoDasAcoes[acao].feito });
      setDialogo(undefined);
    } catch (erro) {
      if (erro instanceof ErroDaApi && erro.status === 400 && dialogo) {
        setErroDoDialogo(erro); // erro num campo do diálogo: ele continua aberto, com o erro no campo
        return;
      }

      setMensagem({
        tipo: 'erro',
        texto:
          erro instanceof ErroDeRede
            ? 'Sem resposta do servidor. A tela foi atualizada com o estado atual: confira antes de tentar de novo.'
            : erro instanceof ErroDaApi
              ? erro.message
              : String(erro),
      });
      setDialogo(undefined);
    } finally {
      setExecutando(undefined);
      await recarregar();
    }
  }

  function clicar(acao: Acao) {
    if (pedeDialogo(acao)) {
      setErroDoDialogo(undefined);
      setDialogo(acao);
    } else {
      void executar(acao);
    }
  }

  const final = atual.status === 'Concluida' || atual.status === 'Cancelada';
  const corrige = podeCorrigir(sessao, atual);

  return (
    <>
      <Voltar />
      <header className="cabecalho-da-demanda">
        <div className="cabecalho-da-demanda__texto">
          <div className="cabecalho-da-demanda__selos">
            <span className="numero-da-demanda">#{atual.numero}</span>
            <SeloDeStatus status={atual.status} />
          </div>
          <h1>{atual.titulo}</h1>
          <p className="cabecalho-da-demanda__meta">
            <Icone nome="empresa" /> {atual.empresa}
            <span aria-hidden="true">·</span>
            <Icone nome="calendario" /> Aberta em {formatarHorario(atual.criadaEm)}
          </p>
        </div>
        {(acoes.length > 0 || corrige) && (
          <div className="acoes" role="group" aria-label="Ações da demanda">
            {corrige && (
              <button type="button" className="botao" disabled={executando !== undefined} onClick={() => setCorrigindo(true)}>
                Corrigir dados
              </button>
            )}
            {acoes.map((acao) => (
              <button
                key={acao}
                type="button"
                className={`botao botao--${DescricaoDasAcoes[acao].estilo}`}
                disabled={executando !== undefined}
                onClick={() => clicar(acao)}
              >
                {executando === acao ? 'Enviando…' : DescricaoDasAcoes[acao].rotulo}
              </button>
            ))}
          </div>
        )}
      </header>

      {mensagem && (
        <Mensagem tipo={mensagem.tipo} aoFechar={() => setMensagem(undefined)}>
          {mensagem.texto}
        </Mensagem>
      )}

      <div className="grade-da-demanda">
        <div className="grade-da-demanda__principal">
          {final && <ResumoDoEncerramento demanda={atual} eventos={historico.dados} />}

          <section className="cartao" aria-labelledby="titulo-descricao">
            <header className="cartao__cabecalho">
              <span className="simbolo simbolo--azul" aria-hidden="true">
                <Icone nome="texto" />
              </span>
              <h2 id="titulo-descricao">Descrição</h2>
            </header>
            {atual.descricao ? <p className="texto-livre">{atual.descricao}</p> : <p className="vazio">Sem descrição.</p>}
          </section>

          <section className="cartao" aria-labelledby="titulo-linha-do-tempo">
            <header className="cartao__cabecalho">
              <span className="simbolo simbolo--azul" aria-hidden="true">
                <Icone nome="historico" />
              </span>
              <h2 id="titulo-linha-do-tempo">Linha do tempo</h2>
              {historico.dados && <span className="contador contador--neutro">{historico.dados.length}</span>}
            </header>
            {historico.dados ? (
              <LinhaDoTempo eventos={historico.dados} />
            ) : historico.erro ? (
              <Mensagem tipo="erro">Não foi possível carregar a linha do tempo: {historico.erro.message}</Mensagem>
            ) : (
              <Carregando />
            )}
          </section>
        </div>

        <aside className="cartao grade-da-demanda__lateral" aria-labelledby="titulo-dados">
          <header className="cartao__cabecalho">
            <span className="simbolo simbolo--azul" aria-hidden="true">
              <Icone nome="aberta" />
            </span>
            <h2 id="titulo-dados">Dados</h2>
          </header>
          <ul className="dados">
            <Dado icone="pessoa" rotulo="Solicitante">
              {atual.solicitante}
            </Dado>
            <Dado icone="empresa" rotulo="Empresa">
              {atual.empresa}
            </Dado>
            {atual.contato && (
              <Dado icone="telefone" rotulo="Contato">
                {atual.contato}
              </Dado>
            )}
            {atual.local && ( // o local saiu do formulário (19/12/2026); o de demandas antigas continua visível
              <Dado icone="local" rotulo="Local">
                {atual.local}
              </Dado>
            )}
            <Dado icone="aberta" rotulo="Aberta por" detalhe={formatarHorario(atual.criadaEm)}>
              {atual.criadaPor.nome}
            </Dado>
            <Dado
              icone="assumida"
              rotulo="Responsável"
              detalhe={atual.assumidaEm ? `Assumida em ${formatarHorario(atual.assumidaEm)}` : undefined}
            >
              {atual.responsavel ? atual.responsavel.nome : <span className="texto-suave">Ninguém ainda</span>}
            </Dado>
          </ul>
        </aside>
      </div>

      <CorrigirDemanda
        demanda={atual}
        aberto={corrigindo}
        aoFechar={() => setCorrigindo(false)}
        aoCorrigir={() => {
          setCorrigindo(false);
          setMensagem({ tipo: 'sucesso', texto: 'Dados corrigidos. A correção ficou na linha do tempo.' });
          void recarregar();
        }}
      />

      <DialogoDaAcao
        demanda={atual}
        acao={dialogo}
        enviando={executando !== undefined}
        erro={erroDoDialogo}
        aoConfirmar={(dados) => dialogo && void executar(dialogo, dados)}
        aoFechar={() => setDialogo(undefined)}
      />
    </>
  );
}

/** "← Voltar" para a tela de onde se veio (a consulta das encerradas volta com os filtros); aberta direto, vai à fila. */
function Voltar() {
  const navegar = useNavigate();
  const veioDoPainel = useLocation().key !== 'default';
  return veioDoPainel ? (
    <button type="button" className="voltar" onClick={() => void navegar(-1)}>
      <Icone nome="voltar" /> Voltar
    </button>
  ) : (
    <Link to="/" className="voltar">
      <Icone nome="voltar" /> Fila
    </Link>
  );
}

function Dado({ icone, rotulo, detalhe, children }: { icone: NomeDoIcone; rotulo: string; detalhe?: string; children: ReactNode }) {
  return (
    <li className="dado">
      <span className="dado__icone" aria-hidden="true">
        <Icone nome={icone} />
      </span>
      <div className="dado__texto">
        <span className="dado__rotulo">{rotulo}</span>
        <span className="dado__valor">{children}</span>
        {detalhe && <span className="dado__detalhe">{detalhe}</span>}
      </div>
    </li>
  );
}

/**
 * O resumo da demanda encerrada (19/12/2026), no alto da tela: quem encerrou e quando, quanto tempo levou desde a
 * abertura e com o responsável (horários do servidor), o valor, a etapa da cobrança e como foi resolvida. Cancelada:
 * o motivo, que está no evento do cancelamento.
 */
function ResumoDoEncerramento({ demanda, eventos }: { demanda: Demanda; eventos: EventoDaDemanda[] | undefined }) {
  const concluida = demanda.status === 'Concluida';
  const fim = demanda.encerradaEm ?? demanda.criadaEm;
  const cancelamento = concluida ? undefined : [...(eventos ?? [])].reverse().find((e) => e.tipo === 'CANCELAMENTO');
  const texto = concluida ? demanda.solucao : cancelamento?.motivo;
  return (
    <section
      className={`cartao resumo-do-encerramento resumo-do-encerramento--${concluida ? 'concluida' : 'cancelada'}`}
      aria-labelledby="titulo-encerramento"
    >
      <header className="resumo-do-encerramento__topo">
        <span className="resumo-do-encerramento__icone" aria-hidden="true">
          <Icone nome={concluida ? 'concluida' : 'cancelada'} />
        </span>
        <div className="resumo-do-encerramento__titulo">
          <h2 id="titulo-encerramento">{concluida ? 'Demanda concluída' : 'Demanda cancelada'}</h2>
          <p>
            por <strong>{demanda.encerradaPor?.nome ?? '—'}</strong> em {formatarHorario(fim)}
          </p>
        </div>
        <Dica lado="esquerda">
          Demanda encerrada: não há mais ações e não existe reabertura. O histórico completo continua guardado na linha do
          tempo.
        </Dica>
      </header>

      <dl className="indicadores">
        <Indicador icone="cronometro" rotulo="Tempo total">
          {formatarDuracao(minutosEntre(demanda.criadaEm, fim))}
        </Indicador>
        {demanda.assumidaEm && (
          <Indicador icone="assumida" rotulo={concluida ? 'Atendimento' : 'Estava com'}>
            {concluida ? formatarDuracao(minutosEntre(demanda.assumidaEm, fim)) : (demanda.responsavel?.nome ?? '—')}
          </Indicador>
        )}
        {concluida && (
          <Indicador icone="cifrao" rotulo="Valor">
            {demanda.valor === null ? <span className="texto-suave">Sem valor</span> : formatarValor(demanda.valor)}
          </Indicador>
        )}
        {concluida && (
          <Indicador icone="enviada" rotulo="Cobrança">
            {demanda.cobranca ? (
              <span className={`etapa etapa--${demanda.cobranca}`}>{RotuloDaEtapa[demanda.cobranca]}</span>
            ) : (
              '—'
            )}
          </Indicador>
        )}
      </dl>

      {texto && (
        <div className="resumo-do-encerramento__texto">
          <span className="resumo-do-encerramento__rotulo">{concluida ? 'Como foi resolvido' : 'Motivo do cancelamento'}</span>
          {texto}
        </div>
      )}
    </section>
  );
}

function Indicador({ icone, rotulo, children }: { icone: NomeDoIcone; rotulo: string; children: ReactNode }) {
  return (
    <div className="indicador">
      <dt>
        <Icone nome={icone} />
        {rotulo}
      </dt>
      <dd>{children}</dd>
    </div>
  );
}

/** A cor e o ícone de cada evento: a cor é a do estado em que a demanda fica (como nos botões e nos selos). */
const AparenciaDoEvento: Record<EventoDaDemanda['tipo'], { classe: string; icone: NomeDoIcone }> = {
  CRIACAO: { classe: 'criacao', icone: 'aberta' },
  ACEITE: { classe: 'aceite', icone: 'assumida' },
  NAO_PEGAR: { classe: 'recusa', icone: 'recusa' },
  NAO_CONSIGO_PEGAR: { classe: 'recusa', icone: 'recusa' },
  LEMBRAR_1H: { classe: 'lembrar', icone: 'relogio' },
  DEVOLUCAO: { classe: 'devolucao', icone: 'devolvida' },
  CONCLUSAO: { classe: 'conclusao', icone: 'concluida' },
  CANCELAMENTO: { classe: 'cancelamento', icone: 'cancelada' },
  COBRANCA: { classe: 'cobranca', icone: 'cifrao' },
  EDICAO: { classe: 'edicao', icone: 'aberta' },
};

/**
 * Um item por ação, na ordem dos fatos (ajuste de 26/10/2026: mais fácil de ler). Cada item começa pelo que aconteceu,
 * com a cor e o ícone do estado, e diz quem fez (nome e perfil daquele momento) e o horário do servidor. As respostas
 * aos alertas ficam menores, e os "Não pegar" repetidos da mesma pessoa viram um item só.
 */
function LinhaDoTempo({ eventos }: { eventos: EventoDaDemanda[] }) {
  return (
    <ol className="linha-do-tempo">
      {agruparEventos(eventos).map(({ evento, vezes, ultimoEm }) => {
        const { classe, icone } = AparenciaDoEvento[evento.tipo];
        const resposta = eRespostaAoAlerta(evento.tipo);
        const responsavelDiferente = evento.responsavel && evento.tipo === 'CONCLUSAO' && evento.responsavel.id !== evento.autor.id;
        return (
          <li key={evento.id} className={`evento evento--${classe}${resposta ? ' evento--resposta' : ''}`}>
            <span className="evento__icone" aria-hidden="true">
              <Icone nome={icone} />
            </span>
            <div className="evento__conteudo">
              <div className="evento__topo">
                <p className="evento__titulo">{tituloDoEvento(evento)}</p>
                <time className="evento__horario" dateTime={evento.ocorridoEm}>
                  {formatarHorario(evento.ocorridoEm)}
                </time>
              </div>
              <p className="evento__autor">
                por <strong>{evento.autor.nome}</strong>
                {evento.autor.perfil && ` · ${RotuloDoPerfil[evento.autor.perfil]}`}
                {vezes > 1 && ` · ${vezes} vezes, a última às ${formatarHora(ultimoEm)}`}
              </p>
              {evento.tecnicoAnterior && <p className="evento__dado">Estava com {evento.tecnicoAnterior.nome}</p>}
              {evento.alteracoes && evento.alteracoes.length > 0 && (
                <ul className="evento__alteracoes">
                  {evento.alteracoes.map((alteracao) => (
                    <li key={alteracao.campo}>{descreverAlteracao(alteracao)}</li>
                  ))}
                </ul>
              )}
              {responsavelDiferente && <p className="evento__dado">Atendida por {evento.responsavel!.nome}</p>}
              {evento.valor !== null && evento.valor !== undefined && (
                <p className="evento__valor">Valor do chamado: {formatarValor(evento.valor)}</p>
              )}
              {evento.motivo && (
                <div className="evento__texto">
                  <span className="evento__rotulo">Motivo</span>
                  {evento.motivo}
                </div>
              )}
              {evento.solucao && (
                <div className="evento__texto evento__texto--solucao">
                  <span className="evento__rotulo">Como foi resolvido</span>
                  {evento.solucao}
                </div>
              )}
            </div>
          </li>
        );
      })}
    </ol>
  );
}
