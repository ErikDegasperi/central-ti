import { useEffect, useRef, useState } from 'react';
import { Link, NavLink, Outlet, useMatch, useNavigate } from 'react-router';
import { Avatar, Icone, Mensagem } from '../comum/Componentes';
import type { NovaCobranca } from '../api/contratos';
import { RotuloDoPerfil } from '../regras/textos';
import { formatarValor } from '../regras/valor';
import { useSessaoAberta } from '../sessao/Sessao';
import { useTempoReal, type EstadoDaConexao } from '../tempoReal/TempoReal';
import { NovaDemanda } from './NovaDemanda';

const RotuloDaConexao: Record<EstadoDaConexao, string> = {
  conectando: 'Conectando…',
  conectado: 'Conectado',
  reconectando: 'Reconectando…',
};

/** Estrutura das telas com login: menu lateral, barra superior, conteúdo e os pop-ups silenciosos. */
export function Console() {
  const { sessao, sair } = useSessaoAberta();
  const { estado } = useTempoReal();
  const navegar = useNavigate();
  const [novaAberta, setNovaAberta] = useState(false);
  const [criada, setCriada] = useState<number>();

  return (
    <div className="console">
      <nav className="menu" aria-label="Menu principal">
        <Link to="/" className="marca">
          <span className="marca__simbolo">TI</span>
          <span className="marca__nome">Central TI</span>
        </Link>

        {sessao.permissoes.criarDemanda && (
          <button type="button" className="botao botao--primario menu__nova" onClick={() => setNovaAberta(true)}>
            <Icone nome="mais" /> Nova demanda
          </button>
        )}

        <ul className="menu__itens">
          <li>
            <NavLink to="/" end className="menu__item">
              <Icone nome="fila" /> Fila
            </NavLink>
          </li>
          {sessao.permissoes.devolverOuCancelar && (
            <li>
              <NavLink to="/cobrancas" className="menu__item">
                <Icone nome="cifrao" /> Cobranças
              </NavLink>
            </li>
          )}
          <li>
            <NavLink to="/encerradas" className="menu__item">
              <Icone nome="encerradas" /> Encerradas
            </NavLink>
          </li>
          {sessao.permissoes.administrar && (
            <>
              <li>
                <NavLink to="/usuarios" className="menu__item">
                  <Icone nome="usuarios" /> Usuários
                </NavLink>
              </li>
              <li>
                <NavLink to="/configuracao" className="menu__item">
                  <Icone nome="configuracao" /> Configuração
                </NavLink>
              </li>
            </>
          )}
        </ul>
      </nav>

      <div className="console__area">
        <header className="barra">
          <span className={`conexao conexao--${estado}`} role="status">
            <span className="conexao__ponto" aria-hidden="true" />
            {RotuloDaConexao[estado]}
          </span>
          <div className="barra__usuario">
            <span className="barra__nome">{sessao.nome}</span>
            <span className="barra__perfil">
              {RotuloDoPerfil[sessao.perfil]}
              {sessao.perfil === 'Administrador' && sessao.atendeDemandas && ' · atende demandas'}
            </span>
          </div>
          <Avatar nome={sessao.nome} />
          <button type="button" className="botao botao--discreto" onClick={() => void sair()}>
            <Icone nome="sair" /> Sair
          </button>
        </header>

        {estado === 'reconectando' && (
          <div className="faixa-de-conexao" role="status">
            Sem conexão em tempo real. Tentando reconectar; as listas podem estar desatualizadas.
          </div>
        )}

        <main className="conteudo">
          {criada !== undefined && (
            <Mensagem tipo="sucesso" aoFechar={() => setCriada(undefined)}>
              Demanda <Link to={`/demandas/${criada}`}>#{criada}</Link> criada. Os atendentes livres foram alertados.
            </Mensagem>
          )}
          <Outlet />
        </main>
      </div>

      <AvisosSilenciosos />
      <AvisosDeCobranca />

      <NovaDemanda
        aberta={novaAberta}
        aoFechar={() => setNovaAberta(false)}
        aoCriar={(numero) => {
          setNovaAberta(false);
          setCriada(numero);
          navegar('/');
        }}
      />
    </div>
  );
}

/**
 * Aviso de nova cobrança (recepção e administrador, 27/10/2026): pequeno, em vidro, com som (tocado ao chegar). Some
 * sozinho depois de alguns segundos; o clique leva às cobranças.
 */
function AvisosDeCobranca() {
  const { cobrancas, fecharCobranca } = useTempoReal();
  const navegar = useNavigate();
  if (cobrancas.length === 0) {
    return null;
  }

  return (
    <section className="avisos-de-cobranca" aria-label="Novas cobranças" aria-live="polite">
      {cobrancas.map((aviso) => (
        <AvisoDeCobranca
          key={aviso.numero}
          aviso={aviso}
          aoFechar={() => fecharCobranca(aviso.numero)}
          aoAbrir={() => {
            fecharCobranca(aviso.numero);
            navegar('/cobrancas');
          }}
        />
      ))}
    </section>
  );
}

function AvisoDeCobranca({ aviso, aoFechar, aoAbrir }: { aviso: NovaCobranca; aoFechar: () => void; aoAbrir: () => void }) {
  const fechar = useRef(aoFechar);
  fechar.current = aoFechar;
  useEffect(() => {
    const prazo = setTimeout(() => fechar.current(), 12_000);
    return () => clearTimeout(prazo);
  }, []);

  return (
    <article className="aviso-de-cobranca">
      <button type="button" className="aviso-de-cobranca__corpo" onClick={aoAbrir}>
        <span className="aviso-de-cobranca__icone" aria-hidden="true">
          <Icone nome="cifrao" />
        </span>
        <span className="aviso-de-cobranca__texto">
          <strong>Nova cobrança</strong>
          <span>
            #{aviso.numero} {aviso.titulo}
          </span>
          <span className="aviso-de-cobranca__detalhe">
            {aviso.empresa} · {aviso.valor === null ? 'sem valor' : formatarValor(aviso.valor)} · {aviso.concluidaPor}
          </span>
        </span>
      </button>
      <button type="button" className="aviso__fechar" onClick={aoFechar} aria-label="Fechar aviso">
        ×
      </button>
    </article>
  );
}

/**
 * Pop-up silencioso para os atendentes quando uma demanda entra na fila (RN-41): só o link para ela, sem botões de
 * ação e sem som. Fecha sozinho quando ela sai da fila ou quando o atendente responde em outro lugar.
 */
function AvisosSilenciosos() {
  const { avisos, fecharAviso } = useTempoReal();
  const aberta = Number(useMatch('/demandas/:numero')?.params.numero); // quem já está nela não precisa do aviso
  const visiveis = avisos.filter((alerta) => alerta.numero !== aberta);
  if (visiveis.length === 0) {
    return null;
  }

  return (
    <section className="avisos" aria-label="Novas demandas" aria-live="polite">
      {visiveis.map((alerta) => (
        <article key={alerta.numero} className={`aviso${alerta.origem === 'Devolucao' ? ' aviso--devolucao' : ''}`}>
          <header className="aviso__cabecalho">
            <span className="aviso__tipo">{alerta.origem === 'Devolucao' ? 'Voltou à fila' : 'Nova demanda'}</span>
            <button type="button" className="aviso__fechar" onClick={() => fecharAviso(alerta.numero)} aria-label="Fechar aviso">
              ×
            </button>
          </header>
          <Link className="aviso__link" to={`/demandas/${alerta.numero}`} onClick={() => fecharAviso(alerta.numero)}>
            <span className="numero">#{alerta.numero}</span> {alerta.titulo}
          </Link>
          <p className="aviso__detalhe">
            {[alerta.empresa, alerta.solicitante, alerta.contato].filter(Boolean).join(' · ')}
          </p>
        </article>
      ))}
    </section>
  );
}
