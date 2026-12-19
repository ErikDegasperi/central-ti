import { describe, expect, it } from 'vitest';
import { diferencaDoServidor, esperaLonga, formatarDuracao, minutosDesde, minutosEntre, rotuloDaEspera } from './espera';

const fuso = 'America/Sao_Paulo';
const agora = Date.parse('2026-12-19T17:44:30Z'); // 14:44:30 em São Paulo

describe('espera no quadro (19/12/2026)', () => {
  it('conta os minutos inteiros e nunca fica negativa', () => {
    expect(minutosDesde('2026-12-19T17:32:00Z', agora)).toBe(12);
    expect(minutosDesde('2026-12-19T17:44:00Z', agora)).toBe(0);
    expect(minutosDesde('2026-12-19T17:50:00Z', agora)).toBe(0); // relógios fora de passo: conta como agora
  });

  it.each([
    [0, 'menos de 1 min'],
    [1, '1 min'],
    [59, '59 min'],
    [60, '1 h'],
    [65, '1 h 05 min'],
    [24 * 60, '1 d'],
    [2 * 24 * 60 + 3 * 60 + 10, '2 d 3 h'],
  ])('%i minutos → "%s"', (minutos, esperado) => {
    expect(formatarDuracao(minutos)).toBe(esperado);
  });

  it('mostra o horário absoluto e a duração; com a data quando não é do mesmo dia', () => {
    expect(rotuloDaEspera('2026-12-19T17:32:00Z', agora, fuso)).toBe('desde 14:32 · 12 min');
    expect(rotuloDaEspera('2026-12-18T15:00:00Z', agora, fuso)).toBe('desde 18/12 12:00 · 1 d 2 h');
  });

  it('destaca a partir de 15 minutos aguardando', () => {
    expect(esperaLonga('2026-12-19T17:29:31Z', agora)).toBe(false); // 14 min 59 s
    expect(esperaLonga('2026-12-19T17:29:30Z', agora)).toBe(true);
  });

  it('mede pelo relógio do servidor, mesmo com o PC adiantado ou atrasado (RN-07)', () => {
    const pcAtrasado = agora - 7 * 60_000;
    const diferenca = diferencaDoServidor('2026-12-19T17:44:30Z', pcAtrasado);
    expect(minutosDesde('2026-12-19T17:32:00Z', pcAtrasado + diferenca)).toBe(12);
  });
});

describe('duração entre dois horários do servidor (resumo das encerradas, 19/12/2026)', () => {
  it('minutos inteiros, nunca negativos', () => {
    expect(minutosEntre('2026-12-19T13:00:00Z', '2026-12-19T15:05:59Z')).toBe(125);
    expect(formatarDuracao(minutosEntre('2026-12-19T13:00:00Z', '2026-12-19T15:05:59Z'))).toBe('2 h 05 min');
    expect(minutosEntre('2026-12-19T15:00:00Z', '2026-12-19T14:00:00Z')).toBe(0);
  });
});
