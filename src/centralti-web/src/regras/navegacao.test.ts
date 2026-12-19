import { describe, expect, it } from 'vitest';
import { caminhoDeVolta } from './navegacao';

describe('caminhoDeVolta', () => {
  it('volta para a página do painel que pediu o login (RN-35: o link do pop-up do app)', () => {
    expect(caminhoDeVolta('/demandas/42')).toBe('/demandas/42');
    expect(caminhoDeVolta('/usuarios')).toBe('/usuarios');
  });

  it.each([null, '', 'https://exemplo.com', '//exemplo.com', '/\\exemplo.com', 'javascript:alert(1)'])(
    'nunca leva para outro site: %s → início',
    (volta) => {
      expect(caminhoDeVolta(volta)).toBe('/');
    },
  );
});
