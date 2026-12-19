import type { Alerta, DemandaAlterada } from '../api/contratos';

/**
 * Pop-ups silenciosos do painel (RN-41), só para atendentes: aparecem quando uma demanda entra na fila (criada ou
 * devolvida), com link para ela e sem botões de ação. As repetições e o fim do "Lembrar em 1 hora" são para o app
 * Windows, não para o painel. Quem assume fica ocupado: os pop-ups dele somem (ajuste de 26/10/2026).
 */
export interface EstadoDosAvisos {
  /** Identificadores já recebidos: cada apresentação aparece uma vez só (RN-47). */
  readonly vistos: ReadonlySet<string>;
  /** A versão mais nova de cada demanda que o painel conhece (pelas mudanças recebidas). */
  readonly versoes: ReadonlyMap<number, number>;
  /** Os pop-ups abertos, o mais novo primeiro; um por demanda (RN-24). */
  readonly abertos: readonly Alerta[];
}

export type EventoDosAvisos =
  | { tipo: 'alerta'; alerta: Alerta }
  | { tipo: 'alterada'; alterada: DemandaAlterada }
  | { tipo: 'respondido'; numero: number }
  | { tipo: 'ocupado' }
  | { tipo: 'fechar'; numero: number };

/** Quantos pop-ups ficam abertos ao mesmo tempo; os mais antigos saem. */
export const MaximoDeAvisosAbertos = 4;

export const avisosIniciais: EstadoDosAvisos = { vistos: new Set(), versoes: new Map(), abertos: [] };

export function reduzirAvisos(estado: EstadoDosAvisos, evento: EventoDosAvisos): EstadoDosAvisos {
  switch (evento.tipo) {
    case 'alerta': {
      const { alerta } = evento;
      if (estado.vistos.has(alerta.id)) {
        return estado;
      }

      const vistos = new Set(estado.vistos).add(alerta.id);
      const mudouDepois = alerta.versao < (estado.versoes.get(alerta.numero) ?? 0); // cruzou com o aceite ou o cancelamento
      const entrouNaFila = alerta.origem === 'Criacao' || alerta.origem === 'Devolucao';
      if (mudouDepois || !entrouNaFila) {
        return { ...estado, vistos };
      }

      const outros = estado.abertos.filter((a) => a.numero !== alerta.numero);
      return { ...estado, vistos, abertos: [alerta, ...outros].slice(0, MaximoDeAvisosAbertos) };
    }

    case 'alterada': {
      const { numero, versao, status } = evento.alterada;
      const versoes = new Map(estado.versoes).set(numero, Math.max(versao, estado.versoes.get(numero) ?? 0));
      const abertos = status === 'AguardandoAtendimento' ? estado.abertos : semADemanda(estado.abertos, numero);
      return { ...estado, versoes, abertos };
    }

    case 'ocupado':
      return estado.abertos.length === 0 ? estado : { ...estado, abertos: [] };

    case 'respondido':
    case 'fechar':
      return { ...estado, abertos: semADemanda(estado.abertos, evento.numero) };
  }
}

function semADemanda(abertos: readonly Alerta[], numero: number): readonly Alerta[] {
  return abertos.some((a) => a.numero === numero) ? abertos.filter((a) => a.numero !== numero) : abertos;
}
