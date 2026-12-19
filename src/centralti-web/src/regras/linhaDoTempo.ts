import type { Alteracao, CampoDaDemanda, EventoDaDemanda, TipoDeEvento } from '../api/contratos';
import { RotuloDaEtapa } from './cobranca';
import { formatarHora } from './textos';

/** O nome de cada evento na linha do tempo, com as palavras dos selos de status (ajuste de 26/10/2026). */
export const TituloDoEvento: Record<TipoDeEvento, string> = {
  CRIACAO: 'Demanda aberta',
  ACEITE: 'Assumida',
  NAO_PEGAR: 'Não vai pegar',
  NAO_CONSIGO_PEGAR: 'Indisponível no momento',
  LEMBRAR_1H: 'Lembrar em 1 hora',
  DEVOLUCAO: 'Devolvida à fila',
  CONCLUSAO: 'Concluída',
  CANCELAMENTO: 'Cancelada',
  COBRANCA: 'Cobrança',
  EDICAO: 'Dados corrigidos',
};

/** O nome de cada campo na correção, como na tela da demanda. */
export const RotuloDoCampo: Record<CampoDaDemanda, string> = {
  titulo: 'Título',
  descricao: 'Descrição',
  solicitante: 'Solicitante',
  empresa: 'Empresa',
  local: 'Local',
  contato: 'Contato',
};

/** Uma linha por campo corrigido: "Local: (vazio) → Sala 3". Os textos são mostrados como texto puro (RN-06). */
export function descreverAlteracao({ campo, de, para }: Alteracao): string {
  const valor = (texto: string | null) => (texto === null || texto === '' ? '(vazio)' : texto);
  return `${RotuloDoCampo[campo] ?? campo}: ${valor(de)} → ${valor(para)}`;
}

/** O título, com o horário em que o "Lembrar em 1 hora" acaba, quando o evento o traz. */
export function tituloDoEvento(evento: EventoDaDemanda, fuso?: string): string {
  if (evento.tipo === 'COBRANCA' && evento.cobranca) {
    return `${TituloDoEvento.COBRANCA}: ${RotuloDaEtapa[evento.cobranca]}`;
  }

  return evento.tipo === 'LEMBRAR_1H' && evento.lembrarAte
    ? `${TituloDoEvento.LEMBRAR_1H} (até ${formatarHora(evento.lembrarAte, fuso)})`
    : TituloDoEvento[evento.tipo];
}

/** Respostas a um alerta: não mudam a demanda e aparecem menores na linha do tempo. */
export function eRespostaAoAlerta(tipo: TipoDeEvento): boolean {
  return tipo === 'NAO_PEGAR' || tipo === 'NAO_CONSIGO_PEGAR' || tipo === 'LEMBRAR_1H';
}

/** Um item da linha do tempo: um evento ou, no caso do "Não pegar" repetido, o primeiro e as repetições dele. */
export interface ItemDaLinhaDoTempo {
  evento: EventoDaDemanda;
  /** Quantas vezes (1 se não se repetiu). */
  vezes: number;
  /** O horário da última repetição (igual ao do evento, se não se repetiu). */
  ultimoEm: string;
}

/**
 * Junta os "Não pegar" da mesma pessoa entre duas mudanças da demanda: a cada repetição do alerta, quem não vai pegar
 * responde de novo, e a linha do tempo virava uma lista deles. O item fica na posição do primeiro, com quantas vezes e
 * o horário da última. Nada some: os eventos continuam todos no histórico do servidor.
 */
export function agruparEventos(eventos: EventoDaDemanda[]): ItemDaLinhaDoTempo[] {
  const itens: ItemDaLinhaDoTempo[] = [];
  let naoPegarPorAutor = new Map<string, ItemDaLinhaDoTempo>();
  for (const evento of eventos) {
    if (!eRespostaAoAlerta(evento.tipo)) {
      naoPegarPorAutor = new Map(); // a demanda mudou: as respostas seguintes são de outra rodada
    }

    const chave = `${evento.autor.id ?? evento.autor.nome}`;
    const anterior = evento.tipo === 'NAO_PEGAR' ? naoPegarPorAutor.get(chave) : undefined;
    if (anterior) {
      anterior.vezes++;
      anterior.ultimoEm = evento.ocorridoEm;
      continue;
    }

    const item = { evento, vezes: 1, ultimoEm: evento.ocorridoEm };
    itens.push(item);
    if (evento.tipo === 'NAO_PEGAR') {
      naoPegarPorAutor.set(chave, item);
    }
  }

  return itens;
}
