import { describe, expect, it } from 'vitest';
import type { EventoDaDemanda, TipoDeEvento } from '../api/contratos';
import { agruparEventos, descreverAlteracao, tituloDoEvento } from './linhaDoTempo';

const fuso = 'America/Sao_Paulo';
let proximoId = 1;

function evento(tipo: TipoDeEvento, autor: number, minuto: number, extra: Partial<EventoDaDemanda> = {}): EventoDaDemanda {
  return {
    id: proximoId++,
    tipo,
    ocorridoEm: `2026-10-19T17:${String(minuto).padStart(2, '0')}:00Z`,
    autor: { id: autor, nome: `Usuário ${autor}`, perfil: 'Tecnico' },
    statusAnterior: null,
    statusNovo: null,
    motivo: null,
    tecnicoAnterior: null,
    responsavel: null,
    lembrarAte: null,
    valor: null,
    solucao: null,
    cobranca: null,
    ...extra,
  };
}

describe('linha do tempo', () => {
  it('o título usa as palavras dos selos; o "Lembrar" diz até quando', () => {
    expect(tituloDoEvento(evento('ACEITE', 1, 0))).toBe('Assumida');
    expect(tituloDoEvento(evento('DEVOLUCAO', 1, 0))).toBe('Devolvida à fila');
    expect(tituloDoEvento(evento('LEMBRAR_1H', 1, 0, { lembrarAte: '2026-10-19T18:00:00Z' }), fuso)).toBe('Lembrar em 1 hora (até 15:00)');
    expect(tituloDoEvento(evento('LEMBRAR_1H', 1, 0))).toBe('Lembrar em 1 hora');
    // "Não consigo pegar" (fora de uso, eventos antigos): indisponibilidade, distinta da recusa
    expect(tituloDoEvento(evento('NAO_CONSIGO_PEGAR', 1, 0))).toBe('Indisponível no momento');
    expect(tituloDoEvento(evento('NAO_PEGAR', 1, 0))).toBe('Não vai pegar');
    expect(tituloDoEvento(evento('COBRANCA', 1, 0, { cobranca: 'CobrancaRealizada' }))).toBe('Cobrança: Cobrança realizada');
    // "Fiz cobrança" saiu (27/10/2026), mas os eventos antigos continuam legíveis
    expect(tituloDoEvento(evento('COBRANCA', 1, 0, { cobranca: 'CobrancaFeita' }))).toBe('Cobrança: Fiz cobrança');
  });

  it('junta os "Não pegar" da mesma pessoa, mesmo intercalados com os de outra, na posição do primeiro', () => {
    const criacao = evento('CRIACAO', 9, 0);
    const itens = agruparEventos([
      criacao,
      evento('NAO_PEGAR', 1, 1),
      evento('NAO_PEGAR', 2, 2),
      evento('NAO_PEGAR', 1, 6),
      evento('NAO_PEGAR', 2, 7),
      evento('NAO_PEGAR', 1, 11),
    ]);

    expect(itens.map((i) => [i.evento.tipo, i.evento.autor.id, i.vezes])).toEqual([
      ['CRIACAO', 9, 1],
      ['NAO_PEGAR', 1, 3],
      ['NAO_PEGAR', 2, 2],
    ]);
    expect(itens[1].ultimoEm).toBe('2026-10-19T17:11:00Z');
    expect(itens[0].evento).toBe(criacao);
  });

  it('uma mudança da demanda separa as rodadas; o "Lembrar" não se junta e não separa', () => {
    const itens = agruparEventos([
      evento('NAO_PEGAR', 1, 1),
      evento('LEMBRAR_1H', 2, 2),
      evento('NAO_PEGAR', 1, 6),
      evento('ACEITE', 3, 8),
      evento('DEVOLUCAO', 9, 9),
      evento('NAO_PEGAR', 1, 10),
    ]);

    expect(itens.map((i) => [i.evento.tipo, i.vezes])).toEqual([
      ['NAO_PEGAR', 2],
      ['LEMBRAR_1H', 1],
      ['ACEITE', 1],
      ['DEVOLUCAO', 1],
      ['NAO_PEGAR', 1],
    ]);
  });
});

describe('correção dos dados (19/12/2026)', () => {
  it('o título é "Dados corrigidos" e cada campo mostra o antes e o depois', () => {
    expect(tituloDoEvento(evento('EDICAO', 1, 0))).toBe('Dados corrigidos');
    expect(descreverAlteracao({ campo: 'titulo', de: 'Impresora', para: 'Impressora' })).toBe('Título: Impresora → Impressora');
    expect(descreverAlteracao({ campo: 'local', de: null, para: 'Sala 3' })).toBe('Local: (vazio) → Sala 3');
    expect(descreverAlteracao({ campo: 'contato', de: '214', para: null })).toBe('Contato: 214 → (vazio)');
  });

  it('a correção separa as rodadas de "Não pegar" (a demanda mudou)', () => {
    const itens = agruparEventos([evento('NAO_PEGAR', 1, 0), evento('EDICAO', 2, 1), evento('NAO_PEGAR', 1, 2)]);
    expect(itens.map((i) => [i.evento.tipo, i.vezes])).toEqual([
      ['NAO_PEGAR', 1],
      ['EDICAO', 1],
      ['NAO_PEGAR', 1],
    ]);
  });
});
