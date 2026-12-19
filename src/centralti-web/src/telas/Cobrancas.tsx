import { useState, type DragEvent } from 'react';
import { Link, useNavigate } from 'react-router';
import { ErroDaApi, novaChaveDeIdempotencia } from '../api/cliente';
import { Rotas, type Demanda, type EtapaDaCobranca, type PaginaDeEncerradas } from '../api/contratos';
import { abrirAoClicar, CabecalhoDaTela, EstadoVazio, Icone, Mensagem, useArrasteDoCartao, type NomeDoIcone } from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import { movimentosDaCobranca, RotuloDaEtapa } from '../regras/cobranca';
import { formatarHorario } from '../regras/textos';
import { formatarValor } from '../regras/valor';
import { useSessaoAberta } from '../sessao/Sessao';
import { useAoMudarDemanda } from '../tempoReal/TempoReal';

/** A cor (as mesmas classes do quadro da fila) e o símbolo de cada coluna. */
const AparenciaDaEtapa: Record<EtapaDaCobranca, { cor: string; icone: NomeDoIcone }> = {
  ACobrar: { cor: 'aguardando', icone: 'cifrao' },
  CobrancaRealizada: { cor: 'concluida', icone: 'concluida' },
};

/**
 * Cobranças (recepção e administrador; pedido do usuário em 27/10/2026): as concluídas, em duas colunas ("Fiz
 * cobrança" saiu a pedido do usuário). Toda concluída entra em "A cobrar"; a recepção marca quando a cobrança foi
 * realizada, e pode voltar para corrigir um engano; os botões e o arrastar entre as colunas fazem o mesmo. Cada coluna mostra as 50 mais
 * recentes; atualiza sozinha a cada mudança.
 */
export function Cobrancas() {
  const { api } = useSessaoAberta();
  const colunas = {
    ACobrar: useEtapa('ACobrar'),
    CobrancaRealizada: useEtapa('CobrancaRealizada'),
  };
  const [enviando, setEnviando] = useState<number>();
  const [erro, setErro] = useState<string>();
  const [arrastando, setArrastando] = useState<{ demanda: Demanda; de: EtapaDaCobranca }>();
  const [alvo, setAlvo] = useState<EtapaDaCobranca>();
  const recarregar = () => Promise.all(Object.values(colunas).map((c) => c.recarregar()));
  useAoMudarDemanda(() => void recarregar());

  async function mover(demanda: Demanda, para: EtapaDaCobranca) {
    setEnviando(demanda.numero);
    setErro(undefined);
    try {
      await api.post(Rotas.cobranca(demanda.numero), {
        versao: demanda.versao,
        etapa: para,
        chaveIdempotencia: novaChaveDeIdempotencia(),
      });
    } catch (falha) {
      setErro(`#${demanda.numero}: ${falha instanceof ErroDaApi ? falha.message : String(falha)}`);
    } finally {
      setEnviando(undefined);
      await recarregar();
    }
  }

  /** Arrastar para qualquer outra coluna move a cobrança (o servidor confere a versão, como nos botões). */
  const zona = (etapa: EtapaDaCobranca) => {
    const aceita = arrastando !== undefined && arrastando.de !== etapa;
    const classes = ['cartao', 'coluna-do-quadro', aceita && 'coluna-do-quadro--aceita', aceita && alvo === etapa && 'coluna-do-quadro--alvo',
      arrastando && !aceita && 'coluna-do-quadro--apagada'];
    return {
      className: classes.filter(Boolean).join(' '),
      onDragOver: (evento: DragEvent) => {
        if (aceita) {
          evento.preventDefault(); // permite soltar aqui
          evento.dataTransfer.dropEffect = 'move';
          setAlvo(etapa);
        }
      },
      onDragLeave: (evento: DragEvent) => {
        if (!evento.currentTarget.contains(evento.relatedTarget as Node | null)) {
          setAlvo((atual) => (atual === etapa ? undefined : atual));
        }
      },
      onDrop: (evento: DragEvent) => {
        evento.preventDefault();
        const solto = arrastando;
        setArrastando(undefined);
        setAlvo(undefined);
        if (solto && aceita) {
          void mover(solto.demanda, etapa);
        }
      },
    };
  };

  return (
    <>
      <CabecalhoDaTela
        titulo="Cobranças"
        dica='Toda demanda concluída entra em "A cobrar". Marque (ou arraste o cartão) quando a cobrança for realizada; dá para voltar se foi engano. Cada coluna mostra as 50 mais recentes e a soma dos valores.'
      />

      {erro && (
        <Mensagem tipo="erro" aoFechar={() => setErro(undefined)}>
          {erro}
        </Mensagem>
      )}

      <div className={`quadro quadro--duas-colunas${arrastando ? ' quadro--arrastando' : ''}`}>
        {(Object.keys(colunas) as EtapaDaCobranca[]).map((etapa) => {
          const { dados } = colunas[etapa];
          const demandas = dados?.demandas ?? [];
          const { cor, icone } = AparenciaDaEtapa[etapa];
          return (
            <section key={etapa} aria-label={RotuloDaEtapa[etapa]} {...zona(etapa)}>
              <header className="cartao__cabecalho">
                <span className={`simbolo-do-estado simbolo-do-estado--${cor}`} aria-hidden="true">
                  <Icone nome={icone} />
                </span>
                <h2>{RotuloDaEtapa[etapa]}</h2>
                <span className={`contador contador--${cor}`}>{dados?.total ?? 0}</span>
                {(dados?.somaDoValor ?? 0) > 0 && <span className="coluna-do-quadro__soma">{formatarValor(dados!.somaDoValor)}</span>}
              </header>
              {demandas.length === 0 ? (
                <EstadoVazio>Nenhuma demanda.</EstadoVazio>
              ) : (
                <ul className="lista-de-demandas">
                  {demandas.map((demanda) => (
                    <CartaoDaCobranca
                      key={demanda.numero}
                      demanda={demanda}
                      etapa={etapa}
                      enviando={enviando === demanda.numero}
                      bloqueado={enviando !== undefined}
                      arrastando={arrastando?.demanda.numero === demanda.numero}
                      aoMover={(para) => void mover(demanda, para)}
                      aoComecar={() => setArrastando({ demanda, de: etapa })}
                      aoTerminar={() => {
                        setArrastando(undefined);
                        setAlvo(undefined);
                      }}
                    />
                  ))}
                </ul>
              )}
              {(dados?.total ?? 0) > demandas.length && (
                <p className="coluna-do-quadro__rodape texto-suave">
                  Mostrando as {demandas.length} mais recentes de {dados!.total}.
                </p>
              )}
            </section>
          );
        })}
      </div>
    </>
  );
}

function useEtapa(etapa: EtapaDaCobranca) {
  const { api } = useSessaoAberta();
  return useCarregar(() => api.get<PaginaDeEncerradas>(`${Rotas.encerradas}?cobranca=${etapa}`), [api, etapa]);
}

function CartaoDaCobranca({
  demanda,
  etapa,
  enviando,
  bloqueado,
  arrastando,
  aoMover,
  aoComecar,
  aoTerminar,
}: {
  demanda: Demanda;
  etapa: EtapaDaCobranca;
  enviando: boolean;
  bloqueado: boolean;
  arrastando: boolean;
  aoMover: (para: EtapaDaCobranca) => void;
  aoComecar: () => void;
  aoTerminar: () => void;
}) {
  const navegar = useNavigate();
  const arraste = useArrasteDoCartao();
  return (
    <li
      className={`linha-da-demanda linha-da-demanda--clicavel linha-da-cobranca${bloqueado ? '' : ' linha-da-demanda--arrastavel'}${arrastando ? ' linha-da-demanda--arrastando' : ''}`}
      draggable={!bloqueado}
      title={bloqueado ? undefined : 'Clique para abrir; arraste para outra coluna'}
      onClick={(e) => abrirAoClicar(e, demanda.numero, navegar)}
      onPointerDown={arraste.onPointerDown}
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
        <p className="linha-da-demanda__detalhe linha-da-demanda__espera">
          <Icone nome="concluida" />
          {demanda.encerradaPor?.nome} · {formatarHorario(demanda.encerradaEm!)}
        </p>
        <p className="linha-da-cobranca__rodape">
          <span className={demanda.valor === null ? 'etiqueta etiqueta--sem-margem' : 'valor'}>
            {demanda.valor === null ? 'sem valor' : formatarValor(demanda.valor)}
          </span>
          {movimentosDaCobranca(etapa).map(({ para, rotulo, avanca }) => (
            <button
              key={para}
              type="button"
              className={`botao botao--pequeno ${avanca ? 'botao--sucesso' : 'botao--discreto'}`}
              disabled={bloqueado}
              onClick={() => aoMover(para)}
            >
              {enviando && avanca ? 'Enviando…' : rotulo}
            </button>
          ))}
        </p>
      </div>
    </li>
  );
}
