import { describe, expect, it } from 'vitest';
import type { Perfil, Sessao, Status } from '../api/contratos';
import { acaoDoArraste, podeArrastar, type Destino } from './quadro';

// Ajuste de 26/10/2026: o quadro da fila com arrastar e soltar; a lixeira cancela (o histórico fica guardado).
function sessao(perfil: Perfil, atendeDemandas = false, id = 7): Sessao {
  const administrador = perfil === 'Administrador';
  return {
    id,
    nome: 'Quem usa',
    login: 'quem',
    perfil,
    atendeDemandas,
    permissoes: {
      criarDemanda: perfil !== 'Tecnico',
      atender: perfil === 'Tecnico' || (administrador && atendeDemandas),
      devolverOuCancelar: perfil !== 'Tecnico',
      administrar: administrador,
      editar: perfil !== 'Tecnico',
    },
  };
}

const demanda = (status: Status, responsavelId: number | null = null) => ({
  status,
  responsavel: responsavelId === null ? null : { id: responsavelId, nome: 'Responsável' },
});

const destinos: Destino[] = ['aguardando', 'emAtendimento', 'concluidas', 'lixeira'];
const acoes = (s: Sessao, d: ReturnType<typeof demanda>) => destinos.map((destino) => acaoDoArraste(s, d, destino) ?? '-');

describe('arrastar e soltar no quadro', () => {
  it('aguardando: o atendente arrasta para Em atendimento (assume); recepção e administrador, para a lixeira (cancela)', () => {
    expect(acoes(sessao('Tecnico'), demanda('AguardandoAtendimento'))).toEqual(['-', 'assumir', '-', '-']);
    expect(acoes(sessao('Recepcao'), demanda('AguardandoAtendimento'))).toEqual(['-', '-', '-', 'cancelar']);
    expect(acoes(sessao('Administrador', true), demanda('AguardandoAtendimento'))).toEqual(['-', 'assumir', '-', 'cancelar']);
  });

  it('em atendimento: o responsável conclui; recepção e administrador também devolvem e cancelam', () => {
    expect(acoes(sessao('Tecnico'), demanda('EmAtendimento', 7))).toEqual(['-', '-', 'concluir', '-']);
    expect(acoes(sessao('Recepcao'), demanda('EmAtendimento', 99))).toEqual(['devolver', '-', 'concluir', 'cancelar']);
  });

  it('o técnico não mexe na demanda de outro técnico (nem a arrasta)', () => {
    expect(acoes(sessao('Tecnico'), demanda('EmAtendimento', 99))).toEqual(['-', '-', '-', '-']);
    expect(podeArrastar(sessao('Tecnico'), demanda('EmAtendimento', 99))).toBe(false);
  });

  it('encerradas não se arrastam (sem reabertura)', () => {
    for (const status of ['Concluida', 'Cancelada'] as const) {
      expect(podeArrastar(sessao('Administrador', true), demanda(status, 7))).toBe(false);
    }
  });

  it('soltar na mesma coluna não faz nada', () => {
    expect(acaoDoArraste(sessao('Administrador', true), demanda('AguardandoAtendimento'), 'aguardando')).toBeUndefined();
    expect(acaoDoArraste(sessao('Recepcao'), demanda('EmAtendimento', 9), 'emAtendimento')).toBeUndefined();
  });
});
