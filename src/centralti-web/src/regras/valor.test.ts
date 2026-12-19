import { describe, expect, it } from 'vitest';
import { formatarValor, lerValor } from './valor';

describe('valor do chamado (ajuste de 26/10/2026)', () => {
  it.each([
    ['1.234,56', 1234.56],
    ['1234,56', 1234.56],
    ['150', 150],
    ['150,5', 150.5],
    ['150.50', 150.5],
    ['1.234', 1234],
    ['R$ 80,00', 80],
    [' 0 ', 0],
  ])('"%s" vale %s', (texto, esperado) => {
    expect(lerValor(texto)).toBe(esperado);
  });

  it('vazio é "sem valor" (o campo é opcional)', () => {
    expect(lerValor('')).toBeNull();
    expect(lerValor('   ')).toBeNull();
  });

  it.each(['-5', '1,234', '12,3,4', 'abc', '1.2.3', '10,'])('"%s" não é um valor', (texto) => {
    expect(lerValor(texto)).toBeUndefined();
  });

  it('formata em reais', () => {
    expect(formatarValor(1234.5)).toBe('R$ 1.234,50');
    expect(formatarValor(0)).toBe('R$ 0,00');
  });
});
