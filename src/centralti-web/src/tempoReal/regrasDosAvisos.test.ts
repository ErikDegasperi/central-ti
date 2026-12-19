import { describe, expect, it } from 'vitest';
import type { Alerta, OrigemDoAlerta } from '../api/contratos';
import { avisosIniciais, MaximoDeAvisosAbertos, reduzirAvisos, type EstadoDosAvisos } from './regrasDosAvisos';

function alerta(numero: number, origem: OrigemDoAlerta = 'Criacao', versao = 1, id = `${numero}-${origem}-${versao}`): Alerta {
  return {
    id,
    origem,
    numero,
    versao,
    titulo: `Demanda ${numero}`,
    solicitante: 'Maria',
    empresa: 'Financeiro',
    criadaEm: '2026-10-19T13:00:00Z',
    inicioDaDescricao: null,
  };
}

const abertos = (estado: EstadoDosAvisos) => estado.abertos.map((a) => a.numero);

describe('quem assume fica ocupado (ajuste de 26/10/2026)', () => {
  it('os pop-ups silenciosos somem', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1) });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(2) });

    expect(reduzirAvisos(estado, { tipo: 'ocupado' }).abertos).toEqual([]);
  });
});

describe('reduzirAvisos', () => {
  it('mostra o pop-up quando a demanda entra na fila, criada ou devolvida (RN-41)', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1, 'Criacao') });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(2, 'Devolucao', 3) });
    expect(abertos(estado)).toEqual([2, 1]);
  });

  it('não mostra repetição nem fim do "Lembrar em 1 hora": esses são do app Windows', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1, 'Repeticao') });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(2, 'FimDoLembrar') });
    expect(abertos(estado)).toEqual([]);
  });

  it('apresenta cada identificador uma vez só, mesmo depois de fechado (RN-47, CA-30)', () => {
    const repetido = alerta(1);
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: repetido });
    estado = reduzirAvisos(estado, { tipo: 'fechar', numero: 1 });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: repetido });
    expect(abertos(estado)).toEqual([]);
  });

  it('um pop-up por demanda: um alerta novo da mesma demanda substitui o anterior (RN-24)', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1, 'Criacao', 1) });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(2) });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(1, 'Devolucao', 3) });
    expect(estado.abertos.map((a) => [a.numero, a.versao])).toEqual([[1, 3], [2, 1]]);
  });

  it('fecha o pop-up quando a demanda sai da fila ou quando o usuário responde (RN-23, RN-50)', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1) });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(2) });
    estado = reduzirAvisos(estado, { tipo: 'alterada', alterada: { numero: 1, versao: 2, status: 'EmAtendimento' } });
    estado = reduzirAvisos(estado, { tipo: 'respondido', numero: 2 });
    expect(abertos(estado)).toEqual([]);
  });

  it('a mudança para "Aguardando" (a própria criação) não fecha o pop-up', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alerta', alerta: alerta(1) });
    estado = reduzirAvisos(estado, { tipo: 'alterada', alterada: { numero: 1, versao: 1, status: 'AguardandoAtendimento' } });
    expect(abertos(estado)).toEqual([1]);
  });

  it('descarta o alerta mais antigo que a última mudança da demanda (cruzou com o aceite: CONC-09)', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alterada', alterada: { numero: 1, versao: 2, status: 'EmAtendimento' } });
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(1, 'Criacao', 1) });
    expect(abertos(estado)).toEqual([]);

    // Devolvida de novo: a versão 3 é mais nova e aparece.
    estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(1, 'Devolucao', 3) });
    expect(abertos(estado)).toEqual([1]);
  });

  it('uma mudança antiga que chega depois não faz a versão conhecida voltar', () => {
    let estado = reduzirAvisos(avisosIniciais, { tipo: 'alterada', alterada: { numero: 1, versao: 4, status: 'EmAtendimento' } });
    estado = reduzirAvisos(estado, { tipo: 'alterada', alterada: { numero: 1, versao: 2, status: 'EmAtendimento' } });
    expect(estado.versoes.get(1)).toBe(4);
  });

  it(`mantém no máximo ${MaximoDeAvisosAbertos} pop-ups, o mais novo primeiro`, () => {
    let estado = avisosIniciais;
    for (let numero = 1; numero <= MaximoDeAvisosAbertos + 2; numero++) {
      estado = reduzirAvisos(estado, { tipo: 'alerta', alerta: alerta(numero) });
    }

    expect(abertos(estado)).toEqual([6, 5, 4, 3]);
  });
});
