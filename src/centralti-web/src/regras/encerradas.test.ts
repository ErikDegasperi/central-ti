import { describe, expect, it } from 'vitest';
import {
  consultaDeEncerradas,
  datasDoPeriodo,
  enderecoDosFiltros,
  lerFiltros,
  periodoDosFiltros,
  periodoInvertido,
  SemFiltros,
  temFiltro,
  textoDoTotal,
  totalDePaginas,
  type InicioDoDia,
} from './encerradas';

/** O início do dia em Brasília (-03:00), sem depender do fuso desta máquina. */
const emBrasilia: InicioDoDia = (ano, mes, dia) => new Date(Date.UTC(ano, mes - 1, dia, 3));

describe('consulta de encerradas (RN-43)', () => {
  it('sem filtros, pede a primeira página sem parâmetros', () => {
    expect(consultaDeEncerradas(SemFiltros, 1, emBrasilia)).toBe('/api/demandas/encerradas');
  });

  it('o período vale para dias inteiros no fuso de quem consulta: "até" vai até o fim do dia', () => {
    const consulta = consultaDeEncerradas({ ...SemFiltros, de: '2026-10-20', ate: '2026-10-20' }, 1, emBrasilia);

    const parametros = new URL(consulta, 'https://x').searchParams;
    expect(parametros.get('de')).toBe('2026-10-20T03:00:00.000Z');
    expect(parametros.get('ate')).toBe('2026-10-21T03:00:00.000Z');
  });

  it('o fim do mês passa para o dia 1 do mês seguinte', () => {
    const consulta = consultaDeEncerradas({ ...SemFiltros, ate: '2026-10-31' }, 1, emBrasilia);

    expect(new URL(consulta, 'https://x').searchParams.get('ate')).toBe('2026-11-01T03:00:00.000Z');
  });

  it('manda só o que foi preenchido, sem os espaços das pontas, e a página a partir da segunda', () => {
    const consulta = consultaDeEncerradas(
      { ...SemFiltros, status: 'Cancelada', responsavel: '7', busca: '  50% & mais ' }, 3, emBrasilia);

    const parametros = new URL(consulta, 'https://x').searchParams;
    expect(Object.fromEntries(parametros)).toEqual({ status: 'Cancelada', responsavel: '7', busca: '50% & mais', pagina: '3' });
  });

  it('o endereço da tela guarda os filtros e volta a eles', () => {
    const filtros = { ...SemFiltros, de: '2026-10-01', status: 'Concluida' as const, busca: 'toner' };

    const lidos = lerFiltros(enderecoDosFiltros(filtros, 2));

    expect(lidos).toEqual({ filtros, pagina: 2 });
    expect(enderecoDosFiltros(SemFiltros).toString()).toBe('');
  });

  it('o que não vale no endereço vira "sem filtro" (inclusive o antigo filtro de solicitante)', () => {
    const lidos = lerFiltros(new URLSearchParams('de=2026-02-30&ate=ontem&status=Aguardando&responsavel=abc&solicitante=Ana&pagina=0'));

    expect(lidos).toEqual({ filtros: SemFiltros, pagina: 1 });
  });

  it('período ao contrário é avisado antes de consultar', () => {
    expect(periodoInvertido({ ...SemFiltros, de: '2026-10-20', ate: '2026-10-19' })).toBe(true);
    expect(periodoInvertido({ ...SemFiltros, de: '2026-10-20', ate: '2026-10-20' })).toBe(false);
    expect(periodoInvertido({ ...SemFiltros, de: '2026-10-20' })).toBe(false);
  });

  it('total e páginas', () => {
    expect(textoDoTotal(0)).toBe('Nenhuma demanda encerrada encontrada');
    expect(textoDoTotal(1)).toBe('1 demanda encontrada');
    expect(textoDoTotal(1234)).toBe('1.234 demandas encontradas');
    expect([totalDePaginas(0, 50), totalDePaginas(50, 50), totalDePaginas(51, 50)]).toEqual([1, 1, 2]);
  });

  it('"Limpar filtros" só aparece com algum filtro em uso', () => {
    expect(temFiltro(SemFiltros)).toBe(false);
    expect(temFiltro({ ...SemFiltros, busca: '   ' })).toBe(false);
    expect(temFiltro({ ...SemFiltros, status: 'Concluida' })).toBe(true);
    expect(temFiltro({ ...SemFiltros, de: '2026-12-01' })).toBe(true);
  });
});

describe('períodos de um clique nas encerradas (19/12/2026)', () => {
  // Uma sexta-feira, 19/12/2026, no meio da tarde (no fuso desta máquina: as datas são do calendário local).
  const hoje = new Date(2026, 11, 19, 15, 30);

  it('cada período vira as datas do calendário de quem consulta', () => {
    expect(datasDoPeriodo('tudo', hoje)).toEqual({ de: '', ate: '' });
    expect(datasDoPeriodo('hoje', hoje)).toEqual({ de: '2026-12-19', ate: '2026-12-19' });
    expect(datasDoPeriodo('7dias', hoje)).toEqual({ de: '2026-12-13', ate: '2026-12-19' });
    expect(datasDoPeriodo('30dias', hoje)).toEqual({ de: '2026-11-20', ate: '2026-12-19' });
    expect(datasDoPeriodo('mes', hoje)).toEqual({ de: '2026-12-01', ate: '2026-12-19' });
  });

  it('atravessa o começo do ano', () => {
    expect(datasDoPeriodo('7dias', new Date(2027, 0, 3))).toEqual({ de: '2026-12-28', ate: '2027-01-03' });
  });

  it('o botão marcado é o do período que as datas representam; outras datas são "personalizado"', () => {
    expect(periodoDosFiltros(SemFiltros, hoje)).toBe('tudo');
    expect(periodoDosFiltros({ ...SemFiltros, ...datasDoPeriodo('30dias', hoje) }, hoje)).toBe('30dias');
    expect(periodoDosFiltros({ ...SemFiltros, de: '2026-12-01', ate: '2026-12-19' }, hoje)).toBe('mes');
    expect(periodoDosFiltros({ ...SemFiltros, de: '2026-10-01', ate: '2026-10-31' }, hoje)).toBe('personalizado');
    expect(periodoDosFiltros({ ...SemFiltros, ate: '2026-12-19' }, hoje)).toBe('personalizado');
  });
});
