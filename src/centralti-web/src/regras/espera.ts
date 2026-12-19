/**
 * Há quanto tempo a demanda espera (pedido do usuário em 19/12/2026). O horário continua absoluto, e a duração vem ao
 * lado ("desde 14:32 · 12 min"). A duração é medida pelo relógio do servidor (o `agora` da fila), e não pelo do PC, que
 * pode estar errado (RN-07): o painel guarda a diferença entre os dois e a aplica ao relógio local enquanto conta.
 */

/** A partir de quantos minutos aguardando o cartão fica destacado no quadro. */
export const MinutosDeEsperaLonga = 15;

/** Quanto o relógio do servidor está à frente do relógio do PC, em milissegundos (negativo: atrás). */
export function diferencaDoServidor(agoraDoServidor: string, agoraDoPc: number): number {
  return Date.parse(agoraDoServidor) - agoraDoPc;
}

/** Minutos inteiros desde o horário (nunca negativo: um horário "no futuro" conta como agora). */
export function minutosDesde(desde: string, agoraDoServidor: number): number {
  return Math.max(0, Math.floor((agoraDoServidor - Date.parse(desde)) / 60_000));
}

/**
 * Minutos inteiros entre dois horários do servidor (o resumo das encerradas, 19/12/2026: tempo total e de atendimento).
 * Os dois vêm do servidor, então o relógio do PC não entra na conta (RN-07).
 */
export function minutosEntre(inicio: string, fim: string): number {
  return Math.max(0, Math.floor((Date.parse(fim) - Date.parse(inicio)) / 60_000));
}

/** "menos de 1 min", "12 min", "1 h", "1 h 05 min", "2 d 3 h". */
export function formatarDuracao(minutos: number): string {
  if (minutos < 1) {
    return 'menos de 1 min';
  }

  if (minutos < 60) {
    return `${minutos} min`;
  }

  if (minutos < 24 * 60) {
    const horas = Math.floor(minutos / 60);
    const resto = minutos % 60;
    return resto === 0 ? `${horas} h` : `${horas} h ${String(resto).padStart(2, '0')} min`;
  }

  const dias = Math.floor(minutos / (24 * 60));
  const horas = Math.floor((minutos % (24 * 60)) / 60);
  return horas === 0 ? `${dias} d` : `${dias} d ${horas} h`;
}

/**
 * "desde 14:32 · 12 min"; se não for do mesmo dia (no fuso do navegador), com a data: "desde 18/12 14:32 · 1 d 2 h".
 */
export function rotuloDaEspera(desde: string, agoraDoServidor: number, fuso?: string): string {
  const dia = new Intl.DateTimeFormat('pt-BR', { day: '2-digit', month: '2-digit', timeZone: fuso });
  const hora = new Intl.DateTimeFormat('pt-BR', { hour: '2-digit', minute: '2-digit', timeZone: fuso });
  const inicio = new Date(desde);
  const mesmoDia = dia.format(inicio) === dia.format(new Date(agoraDoServidor));
  const horario = mesmoDia ? hora.format(inicio) : `${dia.format(inicio)} ${hora.format(inicio)}`;
  return `desde ${horario} · ${formatarDuracao(minutosDesde(desde, agoraDoServidor))}`;
}

/** A demanda aguardando já passou do tempo que merece destaque? */
export function esperaLonga(desde: string, agoraDoServidor: number): boolean {
  return minutosDesde(desde, agoraDoServidor) >= MinutosDeEsperaLonga;
}
