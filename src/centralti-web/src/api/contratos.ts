// Espelho dos contratos da API (src/CentralTI.Contracts), no formato JSON (camelCase).
// Horários vêm do servidor, em UTC (texto ISO 8601). Textos são sempre exibidos como texto puro (RN-06).

export type Perfil = 'Recepcao' | 'Tecnico' | 'Administrador';

export type Status = 'AguardandoAtendimento' | 'EmAtendimento' | 'Concluida' | 'Cancelada';

/** O que o perfil permite, calculado pelo servidor; ele confere de novo em cada ação. */
export interface Permissoes {
  criarDemanda: boolean;
  atender: boolean;
  devolverOuCancelar: boolean;
  administrar: boolean;
  /** Corrigir os dados de uma demanda em aberto (recepção e administrador, desde 19/12/2026). */
  editar: boolean;
}

export interface Sessao {
  id: number;
  nome: string;
  login: string;
  perfil: Perfil;
  atendeDemandas: boolean;
  permissoes: Permissoes;
}

export interface UsuarioResumo {
  id: number;
  nome: string;
}

export interface Demanda {
  numero: number;
  titulo: string;
  descricao: string | null;
  solicitante: string;
  empresa: string;
  /** Onde atender e o ramal ou telefone do solicitante: opcionais (desde 19/12/2026). */
  local?: string | null;
  contato?: string | null;
  status: Status;
  criadaPor: UsuarioResumo;
  criadaEm: string;
  responsavel: UsuarioResumo | null;
  assumidaEm: string | null;
  encerradaPor: UsuarioResumo | null;
  encerradaEm: string | null;
  /** Sobe a cada transição; vai junto ao concluir, devolver e cancelar. */
  versao: number;
  /** Valor do chamado em reais e como foi resolvido: só na concluída, se informados ao concluir. */
  valor: number | null;
  solucao: string | null;
  /** A etapa da cobrança: só na concluída (desde 27/10/2026). */
  cobranca: EtapaDaCobranca | null;
}

export type EtapaDaCobranca = 'ACobrar' | 'CobrancaRealizada';

export interface Fila {
  aguardando: Demanda[];
  emAtendimento: Demanda[];
  /** O horário do servidor na resposta: a espera é medida por ele, não pelo relógio do PC (RN-07). */
  agora: string | null;
}

export type StatusEncerrada = Extract<Status, 'Concluida' | 'Cancelada'>;

/** Uma página da consulta de encerradas (RN-43), das mais recentes para as mais antigas, e o total encontrado. */
export interface PaginaDeEncerradas {
  total: number;
  /** A soma dos valores informados ao concluir, de todas as encontradas (não só desta página). */
  somaDoValor: number;
  pagina: number;
  porPagina: number;
  demandas: Demanda[];
}

export type TipoDeEvento =
  | 'CRIACAO'
  | 'ACEITE'
  | 'NAO_PEGAR'
  | 'NAO_CONSIGO_PEGAR' // fora de uso desde 26/10/2026; só nos eventos antigos
  | 'LEMBRAR_1H'
  | 'DEVOLUCAO'
  | 'CONCLUSAO'
  | 'CANCELAMENTO'
  | 'COBRANCA'
  | 'EDICAO';

/** Os campos que a correção pode mudar, como o servidor os nomeia. */
export type CampoDaDemanda = 'titulo' | 'descricao' | 'solicitante' | 'empresa' | 'local' | 'contato';

/** Um campo corrigido: o valor de antes e o novo (nulo = vazio). */
export interface Alteracao {
  campo: CampoDaDemanda;
  de: string | null;
  para: string | null;
}

/** Um evento da linha do tempo, na ordem dos fatos; autor com nome e perfil daquele momento. */
export interface EventoDaDemanda {
  id: number;
  tipo: TipoDeEvento;
  ocorridoEm: string;
  autor: { id: number | null; nome: string; perfil: Perfil | null };
  statusAnterior: Status | null;
  statusNovo: Status | null;
  motivo: string | null;
  tecnicoAnterior: UsuarioResumo | null;
  responsavel: UsuarioResumo | null;
  lembrarAte: string | null;
  /** Na conclusão: o valor e como foi resolvido, como foram informados. */
  valor: number | null;
  solucao: string | null;
  /** Na mudança da cobrança: a etapa nova (nos eventos antigos, também 'CobrancaFeita', que saiu). */
  cobranca: EtapaDaCobranca | 'CobrancaFeita' | null;
  /** Na correção (EDICAO): os campos que mudaram. */
  alteracoes?: Alteracao[] | null;
}

export interface Usuario {
  id: number;
  nome: string;
  login: string;
  perfil: Perfil;
  atendeDemandas: boolean;
  ativo: boolean;
  criadoEm: string;
}

export interface Configuracao {
  intervaloRepeticaoMinutos: number;
}

// ---------- Tempo real (SignalR; ver CentralTI.Contracts/TempoReal) ----------

export const RotaDoTempoReal = '/tempo-real';

export const EventosDeTempoReal = {
  alerta: 'Alerta',
  demandaAlterada: 'DemandaAlterada',
  alertaRespondido: 'AlertaRespondido',
  atendenteOcupado: 'AtendenteOcupado',
  novaCobranca: 'NovaCobranca',
} as const;

/** Uma demanda concluída entrou em "A cobrar" (só para a recepção e o administrador). */
export interface NovaCobranca {
  numero: number;
  titulo: string;
  empresa: string;
  valor: number | null;
  concluidaPorId: number;
  concluidaPor: string;
}

export type OrigemDoAlerta = 'Criacao' | 'Devolucao' | 'Repeticao' | 'FimDoLembrar';

export interface Alerta {
  id: string;
  origem: OrigemDoAlerta;
  numero: number;
  versao: number;
  titulo: string;
  solicitante: string;
  empresa: string;
  criadaEm: string;
  inicioDaDescricao: string | null;
  local?: string | null;
  contato?: string | null;
}

export interface DemandaAlterada {
  numero: number;
  versao: number;
  status: Status;
}

export interface AlertaRespondido {
  numero: number;
}

// ---------- Rotas da API ----------

const demandas = '/api/demandas';
const usuarios = '/api/usuarios';

export const Rotas = {
  csrf: '/api/autenticacao/csrf',
  entrar: '/api/autenticacao/entrar',
  sair: '/api/autenticacao/sair',
  sessao: '/api/autenticacao/sessao',
  demandas,
  fila: `${demandas}/fila`,
  encerradas: `${demandas}/encerradas`,
  responsaveisDeEncerradas: `${demandas}/encerradas/responsaveis`,
  demanda: (numero: number) => `${demandas}/${numero}`,
  historico: (numero: number) => `${demandas}/${numero}/historico`,
  assumir: (numero: number) => `${demandas}/${numero}/assumir`,
  concluir: (numero: number) => `${demandas}/${numero}/concluir`,
  devolver: (numero: number) => `${demandas}/${numero}/devolver`,
  cancelar: (numero: number) => `${demandas}/${numero}/cancelar`,
  cobranca: (numero: number) => `${demandas}/${numero}/cobranca`,
  editar: (numero: number) => `${demandas}/${numero}/editar`,
  naoPegar: (numero: number) => `${demandas}/${numero}/nao-pegar`,
  lembrarEm1Hora: (numero: number) => `${demandas}/${numero}/lembrar-em-1-hora`,
  usuarios,
  usuario: (id: number) => `${usuarios}/${id}`,
  senha: (id: number) => `${usuarios}/${id}/senha`,
  desativar: (id: number) => `${usuarios}/${id}/desativar`,
  reativar: (id: number) => `${usuarios}/${id}/reativar`,
  configuracao: '/api/configuracao',
} as const;

/** Cabeçalho do token anti-CSRF, exigido em todo POST/PUT/PATCH/DELETE da API. */
export const CabecalhoCsrf = 'X-CSRF-TOKEN';
