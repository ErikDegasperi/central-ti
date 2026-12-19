import { describe, expect, it } from 'vitest';
import type { NovaCobranca, Sessao } from '../api/contratos';
import { deveAvisarCobranca, movimentosDaCobranca } from './cobranca';

const sessao = (id: number, devolverOuCancelar: boolean): Sessao => ({
  id,
  nome: 'Teste',
  login: 'teste',
  perfil: devolverOuCancelar ? 'Recepcao' : 'Tecnico',
  atendeDemandas: false,
  permissoes: { criarDemanda: devolverOuCancelar, atender: !devolverOuCancelar, devolverOuCancelar, administrar: false, editar: devolverOuCancelar },
});

const aviso: NovaCobranca = { numero: 7, titulo: 'Impressora', empresa: 'Horizonte', valor: 150, concluidaPorId: 5, concluidaPor: 'Tiago' };

describe('cobrança', () => {
  it('A cobrar avança para Cobrança realizada, que pode voltar', () => {
    expect(movimentosDaCobranca('ACobrar').map((m) => [m.para, m.avanca])).toEqual([['CobrancaRealizada', true]]);
    expect(movimentosDaCobranca('CobrancaRealizada').map((m) => [m.rotulo, m.avanca])).toEqual([['Voltar para A cobrar', false]]);
  });

  it('o aviso vai para a recepção e o administrador, menos para quem concluiu', () => {
    expect(deveAvisarCobranca(sessao(1, true), aviso)).toBe(true);
    expect(deveAvisarCobranca(sessao(5, true), aviso)).toBe(false); // quem concluiu
    expect(deveAvisarCobranca(sessao(2, false), aviso)).toBe(false); // técnico
  });
});
