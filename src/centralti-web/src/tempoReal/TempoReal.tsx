import { HttpError, HubConnectionBuilder, LogLevel, type HubConnection, type RetryContext } from '@microsoft/signalr';
import { createContext, useCallback, useContext, useEffect, useReducer, useRef, useState, type ReactNode } from 'react';
import { ErroDaApi } from '../api/cliente';
import {
  EventosDeTempoReal,
  RotaDoTempoReal,
  Rotas,
  type Alerta,
  type AlertaRespondido,
  type DemandaAlterada,
  type NovaCobranca,
} from '../api/contratos';
import { deveAvisarCobranca } from '../regras/cobranca';
import { useSessaoAberta } from '../sessao/Sessao';
import { avisosIniciais, reduzirAvisos } from './regrasDosAvisos';
import { prepararSom, tocarAvisoDeCobranca } from './som';

export type EstadoDaConexao = 'conectando' | 'conectado' | 'reconectando';

/** `numero` da demanda que mudou, ou `null` quando tudo pode ter mudado (a conexão acabou de voltar). */
export type OuvinteDeMudancas = (numero: number | null) => void;

interface ValorDoTempoReal {
  estado: EstadoDaConexao;
  /** Pop-ups silenciosos abertos (RN-41). */
  avisos: readonly Alerta[];
  fecharAviso(numero: number): void;
  /** Avisos de nova cobrança (recepção e administrador, desde 27/10/2026), os mais novos primeiro. */
  cobrancas: readonly NovaCobranca[];
  fecharCobranca(numero: number): void;
  /** Avisa a cada mudança de demanda; devolve a função que cancela. */
  inscrever(ouvinte: OuvinteDeMudancas): () => void;
}

const Contexto = createContext<ValorDoTempoReal | null>(null);

/** Esperas entre as tentativas de reconectar: tenta sempre, até a sessão acabar (RN-51). */
const Esperas = [0, 2_000, 5_000, 10_000];
const EsperaMaxima = 15_000;

function semSessao(erro: unknown): boolean {
  return erro instanceof HttpError && (erro.statusCode === 401 || erro.statusCode === 403);
}

/**
 * A conexão em tempo real do painel. Ela só avisa: quando algo muda, a tela consulta a API de novo (o servidor é a
 * fonte da verdade, RN-44). Ao reconectar, avisa que tudo pode ter mudado, e as telas consultam tudo de novo.
 */
export function TempoRealProvider({ children }: { children: ReactNode }) {
  const { api, sessao, perder } = useSessaoAberta();
  const atende = sessao.permissoes.atender;
  const [estado, setEstado] = useState<EstadoDaConexao>('conectando');
  const [avisos, despachar] = useReducer(reduzirAvisos, avisosIniciais);
  const [cobrancas, setCobrancas] = useState<readonly NovaCobranca[]>([]);
  const sessaoAtual = useRef(sessao); // sem reconectar a cada nova consulta da sessão
  sessaoAtual.current = sessao;

  useEffect(prepararSom, []);
  const ouvintes = useRef(new Set<OuvinteDeMudancas>());

  const avisarMudanca = useCallback((numero: number | null) => {
    for (const ouvinte of ouvintes.current) {
      ouvinte(numero);
    }
  }, []);

  useEffect(() => {
    let parada = false;
    let espera: ReturnType<typeof setTimeout> | undefined;

    // A sessão acabou? (A conexão não diz o motivo de uma recusa; a API diz.)
    const conferirSessao = async () => {
      try {
        await api.get(Rotas.sessao);
      } catch (erro) {
        if (erro instanceof ErroDaApi && erro.status === 401) {
          perder();
        }
      }
    };

    const conexao: HubConnection = new HubConnectionBuilder()
      .withUrl(RotaDoTempoReal)
      .withAutomaticReconnect({
        nextRetryDelayInMilliseconds: (contexto: RetryContext) =>
          semSessao(contexto.retryReason) ? null : (Esperas[contexto.previousRetryCount] ?? EsperaMaxima),
      })
      .configureLogging(LogLevel.Warning)
      .build();

    conexao.on(EventosDeTempoReal.alerta, (alerta: Alerta) => {
      if (atende) {
        despachar({ tipo: 'alerta', alerta });
      }
    });
    conexao.on(EventosDeTempoReal.demandaAlterada, (alterada: DemandaAlterada) => {
      despachar({ tipo: 'alterada', alterada });
      avisarMudanca(alterada.numero);
    });
    conexao.on(EventosDeTempoReal.alertaRespondido, ({ numero }: AlertaRespondido) => despachar({ tipo: 'respondido', numero }));
    conexao.on(EventosDeTempoReal.atendenteOcupado, () => despachar({ tipo: 'ocupado' }));
    conexao.on(EventosDeTempoReal.novaCobranca, (aviso: NovaCobranca) => {
      if (deveAvisarCobranca(sessaoAtual.current, aviso)) {
        setCobrancas((atuais) => [aviso, ...atuais.filter((c) => c.numero !== aviso.numero)].slice(0, 3));
        tocarAvisoDeCobranca();
      }
    });
    conexao.onreconnecting(() => setEstado('reconectando'));
    conexao.onreconnected(() => {
      setEstado('conectado');
      avisarMudanca(null);
    });
    conexao.onclose(() => {
      if (!parada) {
        setEstado('reconectando');
        void conferirSessao();
        espera = setTimeout(iniciar, EsperaMaxima);
      }
    });

    async function iniciar() {
      try {
        await conexao.start();
        if (!parada) {
          setEstado('conectado');
          avisarMudanca(null);
        }
      } catch (erro) {
        if (parada) {
          return;
        }

        setEstado('reconectando');
        if (semSessao(erro)) {
          await conferirSessao();
        } else {
          espera = setTimeout(iniciar, EsperaMaxima);
        }
      }
    }

    void iniciar();
    return () => {
      parada = true;
      clearTimeout(espera);
      void conexao.stop();
    };
  }, [api, atende, perder, avisarMudanca]);

  const fecharAviso = useCallback((numero: number) => despachar({ tipo: 'fechar', numero }), []);
  const fecharCobranca = useCallback(
    (numero: number) => setCobrancas((atuais) => atuais.filter((c) => c.numero !== numero)),
    [],
  );

  const inscrever = useCallback((ouvinte: OuvinteDeMudancas) => {
    ouvintes.current.add(ouvinte);
    return () => {
      ouvintes.current.delete(ouvinte);
    };
  }, []);

  return (
    <Contexto.Provider value={{ estado, avisos: avisos.abertos, fecharAviso, cobrancas, fecharCobranca, inscrever }}>
      {children}
    </Contexto.Provider>
  );
}

export function useTempoReal(): ValorDoTempoReal {
  const valor = useContext(Contexto);
  if (!valor) {
    throw new Error('useTempoReal fora do TempoRealProvider.');
  }

  return valor;
}

/**
 * Chama `aoMudar` quando a demanda indicada muda (ou qualquer uma, sem `numero`), e quando a conexão volta. Várias
 * mudanças seguidas viram uma chamada só (as listas são consultadas de novo a cada chamada).
 */
export function useAoMudarDemanda(aoMudar: () => void, numero?: number) {
  const { inscrever } = useTempoReal();
  const atual = useRef(aoMudar);
  atual.current = aoMudar;

  useEffect(() => {
    let agendada: ReturnType<typeof setTimeout> | undefined;
    const cancelar = inscrever((mudou) => {
      if (numero === undefined || mudou === null || mudou === numero) {
        clearTimeout(agendada);
        agendada = setTimeout(() => atual.current(), 150);
      }
    });
    return () => {
      clearTimeout(agendada);
      cancelar();
    };
  }, [inscrever, numero]);
}
