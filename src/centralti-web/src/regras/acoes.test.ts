import { describe, expect, it } from 'vitest';
import type { Perfil, Sessao, Status } from '../api/contratos';
import { acoesPermitidas, podeCorrigir } from './acoes';

// WEB-03: botões por perfil. Recepção: Concluir, Devolver, Cancelar. Atendente: Assumir, Não pegar, Lembrar em 1 hora
// e Concluir (as suas); "Não consigo pegar" saiu em 26/10/2026. Administrador: tudo da recepção, mais as do atendente
// se "Atende demandas".
function sessao(perfil: Perfil, atendeDemandas = false, id = 7): Sessao {
  const administrador = perfil === 'Administrador';
  return {
    id,
    nome: 'Fulano',
    login: 'fulano',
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

describe('acoesPermitidas', () => {
  it.each([
    ['Recepcao', false, ['cancelar']],
    ['Tecnico', false, ['assumir', 'naoPegar', 'lembrarEm1Hora']],
    ['Administrador', false, ['cancelar']],
    ['Administrador', true, ['assumir', 'naoPegar', 'lembrarEm1Hora', 'cancelar']],
  ] as const)('aguardando: %s (atende: %s)', (perfil, atende, esperado) => {
    expect(acoesPermitidas(sessao(perfil, atende), demanda('AguardandoAtendimento'))).toEqual(esperado);
  });

  it.each([
    ['Recepcao', false, 99, ['concluir', 'devolver', 'cancelar']],
    ['Administrador', false, 99, ['concluir', 'devolver', 'cancelar']],
    ['Administrador', true, 7, ['concluir', 'devolver', 'cancelar']],
    ['Tecnico', false, 7, ['concluir']], // a sua
    ['Tecnico', false, 99, []], // a de outro técnico (FIM-04)
  ] as const)('em atendimento: %s (atende: %s, responsável %i)', (perfil, atende, responsavel, esperado) => {
    expect(acoesPermitidas(sessao(perfil, atende), demanda('EmAtendimento', responsavel))).toEqual(esperado);
  });

  it.each(['Concluida', 'Cancelada'] as const)('%s não tem nenhuma ação, para nenhum perfil (RN-10)', (status) => {
    for (const perfil of ['Recepcao', 'Tecnico', 'Administrador'] as const) {
      expect(acoesPermitidas(sessao(perfil, true), demanda(status, 7))).toEqual([]);
    }
  });
});

describe('podeCorrigir (19/12/2026)', () => {
  it.each([
    ['Recepcao', 'AguardandoAtendimento', true],
    ['Recepcao', 'EmAtendimento', true],
    ['Administrador', 'EmAtendimento', true],
    ['Tecnico', 'AguardandoAtendimento', false],
    ['Tecnico', 'EmAtendimento', false],
    ['Recepcao', 'Concluida', false],
    ['Administrador', 'Cancelada', false],
  ] as const)('%s, demanda %s: %s', (perfil, status, esperado) => {
    expect(podeCorrigir(sessao(perfil), { status })).toBe(esperado);
  });
});
