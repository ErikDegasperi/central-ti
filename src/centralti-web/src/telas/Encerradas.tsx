import { useEffect, useId, useRef, useState } from 'react';
import { Link, useNavigate, useSearchParams } from 'react-router';
import { ErroDaApi } from '../api/cliente';
import { Rotas, type PaginaDeEncerradas, type UsuarioResumo } from '../api/contratos';
import { abrirAoClicar, CabecalhoDaTela, Carregando, EstadoVazio, Icone, Mensagem, SeloDeStatus } from '../comum/Componentes';
import { useCarregar } from '../comum/useCarregar';
import {
  consultaDeEncerradas,
  datasDoPeriodo,
  enderecoDosFiltros,
  lerFiltros,
  periodoDosFiltros,
  Periodos,
  periodoInvertido,
  SemFiltros,
  temFiltro,
  textoDoTotal,
  totalDePaginas,
  type FiltrosDeEncerradas,
} from '../regras/encerradas';
import { formatarHorario } from '../regras/textos';
import { formatarValor } from '../regras/valor';
import { useSessaoAberta } from '../sessao/Sessao';
import { useAoMudarDemanda } from '../tempoReal/TempoReal';

/**
 * Consulta de encerradas (RN-43, CA-33), para todos os perfis: busca por texto, período do encerramento, status e
 * responsável, com o total encontrado. Só leitura; sem BI nem relatórios (C4). Os filtros ficam no endereço da tela:
 * abrir uma demanda e voltar mantém a consulta. Desde 19/12/2026 (a tela estava poluída): uma barra só, com os períodos
 * de um clique, e cada filtro vale na hora, sem o botão "Filtrar".
 */
export function Encerradas() {
  const { api } = useSessaoAberta();
  const navegar = useNavigate();
  const [parametros, setParametros] = useSearchParams();
  const { filtros, pagina } = lerFiltros(parametros);
  const consulta = consultaDeEncerradas(filtros, pagina);
  const resultado = useCarregar(() => api.get<PaginaDeEncerradas>(consulta), [api, consulta]);
  const responsaveis = useCarregar(() => api.get<UsuarioResumo[]>(Rotas.responsaveisDeEncerradas), [api]);
  useAoMudarDemanda(() => void resultado.recarregar()); // uma demanda encerrada agora entra na consulta

  /** A busca enquanto se digita troca o endereço sem criar uma entrada no histórico a cada letra. */
  const irPara = (novos: FiltrosDeEncerradas, novaPagina = 1, substituir = false) =>
    setParametros(enderecoDosFiltros(novos, novaPagina), { replace: substituir });
  const dados = resultado.dados;
  const paginas = dados ? totalDePaginas(dados.total, dados.porPagina) : 1;

  return (
    <>
      <CabecalhoDaTela
        titulo="Encerradas"
        dica={
          <>
            Demandas concluídas e canceladas, das mais recentes para as mais antigas. A busca procura no título, na
            descrição, no solicitante, na empresa, no contato e na solução. Clique numa demanda para ver o resumo e o
            histórico completo.
          </>
        }
      />

      <BarraDeFiltros filtros={filtros} responsaveis={responsaveis.dados ?? []} aoFiltrar={irPara} />

      {resultado.erro && (
        <Mensagem tipo="erro">
          Não foi possível consultar: {resultado.erro instanceof ErroDaApi ? primeiroErro(resultado.erro) : resultado.erro.message}
        </Mensagem>
      )}

      {resultado.carregando && !dados ? (
        <Carregando />
      ) : (
        dados && (
          <section className={`cartao${resultado.carregando ? ' cartao--atualizando' : ''}`} aria-labelledby="titulo-resultado" aria-busy={resultado.carregando}>
            <header className="cartao__cabecalho">
              <span className="simbolo simbolo--azul" aria-hidden="true">
                <Icone nome="encerradas" />
              </span>
              <h2 id="titulo-resultado" aria-live="polite">
                {textoDoTotal(dados.total)}
              </h2>
              {dados.somaDoValor > 0 && (
                <span className="destaque-do-valor">
                  <span>Soma dos valores</span>
                  <strong>{formatarValor(dados.somaDoValor)}</strong>
                </span>
              )}
            </header>

            {dados.demandas.length === 0 ? (
              <EstadoVazio>
                {dados.total === 0 ? 'Nenhuma demanda com esses filtros.' : 'Esta página não tem demandas.'}
              </EstadoVazio>
            ) : (
              <div className="tabela-com-rolagem">
                <table className="tabela tabela--larga">
                  <thead>
                    <tr>
                      <th scope="col">Demanda</th>
                      <th scope="col">Status</th>
                      <th scope="col">Responsável</th>
                      <th scope="col" className="tabela__numero">
                        Valor
                      </th>
                      <th scope="col">Encerrada em</th>
                    </tr>
                  </thead>
                  <tbody>
                    {dados.demandas.map((demanda) => (
                      <tr
                        key={demanda.numero}
                        className="tabela__linha-clicavel"
                        onClick={(evento) => abrirAoClicar(evento, demanda.numero, navegar)}
                      >
                        <td>
                          <Link to={`/demandas/${demanda.numero}`} className="tabela__link">
                            <span className="numero">#{demanda.numero}</span> {demanda.titulo}
                          </Link>
                          <span className="tabela__subtitulo">
                            {demanda.empresa} · {demanda.solicitante}
                          </span>
                        </td>
                        <td>
                          <SeloDeStatus status={demanda.status} />
                        </td>
                        <td>{demanda.responsavel?.nome ?? <span className="texto-suave">—</span>}</td>
                        <td className="tabela__numero">
                          {demanda.valor === null ? <span className="texto-suave">—</span> : formatarValor(demanda.valor)}
                        </td>
                        <td className="tabela__horario">{demanda.encerradaEm && formatarHorario(demanda.encerradaEm)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {paginas > 1 && (
              <nav className="paginacao" aria-label="Páginas da consulta">
                <button
                  type="button"
                  className="botao botao--discreto botao--pequeno"
                  disabled={pagina <= 1}
                  onClick={() => irPara(filtros, pagina - 1)}
                >
                  ‹ Anterior
                </button>
                <span className="texto-suave">
                  Página {pagina} de {paginas}
                </span>
                <button
                  type="button"
                  className="botao botao--discreto botao--pequeno"
                  disabled={pagina >= paginas}
                  onClick={() => irPara(filtros, pagina + 1)}
                >
                  Próxima ›
                </button>
              </nav>
            )}
          </section>
        )
      )}
    </>
  );
}

/**
 * A barra de filtros: a busca (vale enquanto se digita), os períodos de um clique (com "Personalizado" para escolher as
 * datas), o status e o responsável. Tudo vem do endereço da tela; só o texto da busca e as datas em edição ficam aqui.
 */
function BarraDeFiltros({
  filtros,
  responsaveis,
  aoFiltrar,
}: {
  filtros: FiltrosDeEncerradas;
  responsaveis: UsuarioResumo[];
  aoFiltrar: (filtros: FiltrosDeEncerradas, pagina?: number, substituir?: boolean) => void;
}) {
  const id = useId();
  const atuais = useRef(filtros);
  atuais.current = filtros;
  const [texto, setTexto] = useState(filtros.busca);
  const [datasAbertas, setDatasAbertas] = useState(false);
  const [datas, setDatas] = useState({ de: filtros.de, ate: filtros.ate });
  const hoje = new Date();
  const periodo = periodoDosFiltros(filtros, hoje);
  const mostrarDatas = datasAbertas || periodo === 'personalizado';
  const invertido = periodoInvertido({ ...filtros, ...datas });

  // O endereço mudou por fora (Voltar, "Limpar filtros"): a caixa de busca e as datas acompanham.
  useEffect(() => setTexto((atual) => (atual.trim() === filtros.busca ? atual : filtros.busca)), [filtros.busca]);
  useEffect(() => setDatas({ de: filtros.de, ate: filtros.ate }), [filtros.de, filtros.ate]);

  // A busca vale enquanto se digita, um instante depois da última tecla.
  useEffect(() => {
    if (texto.trim() === atuais.current.busca) {
      return;
    }

    const prazo = window.setTimeout(() => aoFiltrar({ ...atuais.current, busca: texto }, 1, true), 400);
    return () => window.clearTimeout(prazo);
  }, [texto]);

  const mudarData = (campo: 'de' | 'ate', valor: string) => {
    const novas = { ...datas, [campo]: valor };
    setDatas(novas);
    if (!periodoInvertido({ ...filtros, ...novas })) {
      aoFiltrar({ ...filtros, ...novas });
    }
  };

  return (
    <section className="cartao filtros" aria-label="Filtros da consulta">
      <div className="filtros__linha">
        <div className="busca">
          <Icone nome="busca" />
          <input
            type="search"
            aria-label="Buscar nas encerradas"
            placeholder="Buscar por título, solicitante, empresa, solução…"
            value={texto}
            maxLength={120}
            autoComplete="off"
            onChange={(e) => setTexto(e.target.value)}
            onKeyDown={(e) => {
              if (e.key === 'Enter') {
                aoFiltrar({ ...filtros, busca: texto }, 1, true);
              }
            }}
          />
        </div>
        <label className="seletor">
          <Icone nome="pessoa" />
          <span className="so-leitor-de-tela">Responsável</span>
          <select value={filtros.responsavel} onChange={(e) => aoFiltrar({ ...filtros, responsavel: e.target.value })}>
            <option value="">Todos os responsáveis</option>
            {responsaveis.map((r) => (
              <option key={r.id} value={String(r.id)}>
                {r.nome}
              </option>
            ))}
          </select>
        </label>
      </div>

      <div className="filtros__linha">
        <div className="chips" role="group" aria-label="Período do encerramento">
          <Icone nome="calendario" />
          {Periodos.map(({ periodo: p, rotulo }) => (
            <button
              key={p}
              type="button"
              className="chip"
              aria-pressed={!mostrarDatas && periodo === p}
              onClick={() => {
                setDatasAbertas(false);
                aoFiltrar({ ...filtros, ...datasDoPeriodo(p, hoje) });
              }}
            >
              {rotulo}
            </button>
          ))}
          <button type="button" className="chip" aria-pressed={mostrarDatas} onClick={() => setDatasAbertas(true)}>
            Personalizado
          </button>
        </div>

        <div className="segmentado" role="group" aria-label="Status">
          {(
            [
              ['', 'Todas'],
              ['Concluida', 'Concluídas'],
              ['Cancelada', 'Canceladas'],
            ] as const
          ).map(([status, rotulo]) => (
            <button
              key={status}
              type="button"
              aria-pressed={filtros.status === status}
              onClick={() => aoFiltrar({ ...filtros, status })}
            >
              {rotulo}
            </button>
          ))}
        </div>

        {(temFiltro(filtros) || texto.trim() !== '') && (
          <button
            type="button"
            className="botao botao--discreto botao--pequeno filtros__limpar"
            onClick={() => {
              setDatasAbertas(false);
              setTexto('');
              aoFiltrar(SemFiltros);
            }}
          >
            Limpar filtros
          </button>
        )}
      </div>

      {mostrarDatas && (
        <div className="filtros__datas">
          <label htmlFor={`${id}-de`}>Encerradas de</label>
          <input id={`${id}-de`} type="date" value={datas.de} onChange={(e) => mudarData('de', e.target.value)} />
          <label htmlFor={`${id}-ate`}>até</label>
          <input
            id={`${id}-ate`}
            type="date"
            value={datas.ate}
            aria-invalid={invertido || undefined}
            aria-describedby={invertido ? `${id}-erro` : undefined}
            onChange={(e) => mudarData('ate', e.target.value)}
          />
          {invertido && (
            <span id={`${id}-erro`} className="campo__erro">
              O fim do período deve ser depois do início.
            </span>
          )}
        </div>
      )}
    </section>
  );
}

function primeiroErro(erro: ErroDaApi): string {
  return Object.values(erro.erros)[0]?.[0] ?? erro.message;
}
