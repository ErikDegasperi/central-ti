import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { criarCliente, type ClienteDaApi } from '../api/cliente';
import { Rotas, type Sessao } from '../api/contratos';

interface ValorDaSessao {
  api: ClienteDaApi;
  sessao: Sessao | null;
  /** Ainda consultando se há sessão (ao abrir o painel). */
  carregando: boolean;
  /** Recado para a tela de login (ex.: a sessão terminou). */
  aviso: string | null;
  /** `manterConectado`: a sessão sobrevive ao fechamento do navegador por 30 dias sem uso (ajuste de 26/10/2026). */
  entrar(login: string, senha: string, manterConectado?: boolean): Promise<void>;
  sair(): Promise<void>;
  /** Consulta a sessão de novo (ex.: o administrador mudou o próprio "Atende demandas"). */
  recarregar(): Promise<void>;
  /** A sessão terminou do lado do servidor (expirou, usuário desativado, senha trocada). */
  perder(): void;
}

const Contexto = createContext<ValorDaSessao | null>(null);

const SessaoTerminou = 'Sua sessão terminou. Entre novamente.';

export function SessaoProvider({ children }: { children: ReactNode }) {
  const [sessao, setSessao] = useState<Sessao | null>(null);
  const [carregando, setCarregando] = useState(true);
  const [aviso, setAviso] = useState<string | null>(null);

  const perder = useCallback(() => {
    setSessao(null);
    setAviso(SessaoTerminou);
  }, []);

  const api = useMemo(() => criarCliente((rota, opcoes) => fetch(rota, opcoes), perder), [perder]);

  const recarregar = useCallback(async () => {
    try {
      setSessao(await api.get<Sessao>(Rotas.sessao));
    } catch {
      setSessao(null);
    }
  }, [api]);

  useEffect(() => {
    void recarregar().finally(() => setCarregando(false));
  }, [recarregar]);

  const entrar = useCallback(
    async (login: string, senha: string, manterConectado = false) => {
      setSessao(await api.post<Sessao>(Rotas.entrar, { login, senha, manterConectado }));
      setAviso(null);
    },
    [api],
  );

  const sair = useCallback(async () => {
    try {
      await api.post(Rotas.sair);
    } finally {
      setSessao(null);
      setAviso(null);
    }
  }, [api]);

  const valor = useMemo(
    () => ({ api, sessao, carregando, aviso, entrar, sair, recarregar, perder }),
    [api, sessao, carregando, aviso, entrar, sair, recarregar, perder],
  );

  return <Contexto.Provider value={valor}>{children}</Contexto.Provider>;
}

export function useSessao(): ValorDaSessao {
  const valor = useContext(Contexto);
  if (!valor) {
    throw new Error('useSessao fora do SessaoProvider.');
  }

  return valor;
}

/** A sessão aberta (só nas telas que exigem login). */
export function useSessaoAberta(): ValorDaSessao & { sessao: Sessao } {
  const valor = useSessao();
  if (!valor.sessao) {
    throw new Error('Tela exige sessão.');
  }

  return valor as ValorDaSessao & { sessao: Sessao };
}
