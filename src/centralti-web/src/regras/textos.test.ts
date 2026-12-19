import { describe, expect, it } from 'vitest';
import { formatarHora, formatarHorario } from './textos';

const fuso = 'America/Sao_Paulo';

describe('textos', () => {
  it('horário do servidor (UTC) aparece no fuso local, sempre absoluto', () => {
    expect(formatarHorario('2026-10-19T17:05:00Z', fuso)).toBe('19/10/2026, 14:05');
    expect(formatarHora('2026-10-19T17:05:00Z', fuso)).toBe('14:05');
  });
});
