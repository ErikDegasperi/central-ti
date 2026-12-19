import { Rotas, type StatusEncerrada } from '../api/contratos';

/**
 * Os filtros da consulta de encerradas (RN-43), como a tela e o endereço os guardam: datas no formato do campo de data
 * ("2026-10-20"), o id do responsável e o texto da busca; vazio = sem aquele filtro. O filtro separado de solicitante
 * saiu em 19/12/2026 (a tela estava poluída): a busca já procura no solicitante.
 */
export interface FiltrosDeEncerradas {
  de: string;
  ate: string;
  status: '' | StatusEncerrada;
  responsavel: string;
  busca: string;
}

export const SemFiltros: FiltrosDeEncerradas = { de: '', ate: '', status: '', responsavel: '', busca: '' };

const Campos = Object.keys(SemFiltros) as (keyof FiltrosDeEncerradas)[];

/** O início do dia, no fuso do navegador. Os testes passam outro para não depender do fuso da máquina. */
export type InicioDoDia = (ano: number, mes: number, dia: number) => Date;

const inicioDoDiaLocal: InicioDoDia = (ano, mes, dia) => new Date(ano, mes - 1, dia);

/** Lê os filtros e a página do endereço da tela (o que não vale vira "sem filtro"). */
export function lerFiltros(parametros: URLSearchParams): { filtros: FiltrosDeEncerradas; pagina: number } {
  const valor = (campo: string) => (parametros.get(campo) ?? '').trim();
  const data = (campo: string) => (lerData(valor(campo)) ? valor(campo) : '');
  const status = valor('status');
  const filtros: FiltrosDeEncerradas = {
    de: data('de'),
    ate: data('ate'),
    status: status === 'Concluida' || status === 'Cancelada' ? status : '',
    responsavel: /^\d+$/.test(valor('responsavel')) ? valor('responsavel') : '',
    busca: valor('busca'),
  };

  const pagina = Number(parametros.get('pagina'));
  return { filtros, pagina: Number.isInteger(pagina) && pagina >= 1 ? pagina : 1 };
}

/** O endereço da tela para estes filtros, só com o que foi preenchido (para voltar a eles depois). */
export function enderecoDosFiltros(filtros: FiltrosDeEncerradas, pagina = 1): URLSearchParams {
  const parametros = new URLSearchParams();
  for (const campo of Campos) {
    const valor = filtros[campo].trim();
    if (valor) {
      parametros.set(campo, valor);
    }
  }

  if (pagina > 1) {
    parametros.set('pagina', String(pagina));
  }

  return parametros;
}

/**
 * O pedido à API. O período vale para dias inteiros no fuso de quem consulta: "de" vira o início desse dia, e "até"
 * vira o início do dia seguinte (a API inclui o início e exclui o fim).
 */
export function consultaDeEncerradas(
  filtros: FiltrosDeEncerradas, pagina: number, inicioDoDia: InicioDoDia = inicioDoDiaLocal,
): string {
  const parametros = new URLSearchParams();
  const de = lerData(filtros.de);
  if (de) {
    parametros.set('de', inicioDoDia(de.ano, de.mes, de.dia).toISOString());
  }

  const ate = lerData(filtros.ate);
  if (ate) {
    parametros.set('ate', inicioDoDia(ate.ano, ate.mes, ate.dia + 1).toISOString());
  }

  for (const campo of ['status', 'responsavel', 'busca'] as const) {
    const valor = filtros[campo].trim();
    if (valor) {
      parametros.set(campo, valor);
    }
  }

  if (pagina > 1) {
    parametros.set('pagina', String(pagina));
  }

  const consulta = parametros.toString();
  return consulta ? `${Rotas.encerradas}?${consulta}` : Rotas.encerradas;
}

/** O período está ao contrário? (a tela avisa antes de perguntar à API). */
export function periodoInvertido(filtros: FiltrosDeEncerradas): boolean {
  return filtros.de !== '' && filtros.ate !== '' && filtros.ate < filtros.de;
}

/** Algum filtro em uso? (a tela só mostra "Limpar filtros" quando há o que limpar). */
export function temFiltro(filtros: FiltrosDeEncerradas): boolean {
  return Campos.some((campo) => filtros[campo].trim() !== '');
}

/**
 * Os períodos de um clique (19/12/2026), no lugar dos dois campos de data sempre abertos. "Personalizado" abre as datas.
 * Os dias são do calendário de quem consulta: "7 dias" = hoje e os 6 anteriores.
 */
export type Periodo = 'tudo' | 'hoje' | '7dias' | '30dias' | 'mes' | 'personalizado';

export const Periodos: { periodo: Exclude<Periodo, 'personalizado'>; rotulo: string }[] = [
  { periodo: 'tudo', rotulo: 'Tudo' },
  { periodo: 'hoje', rotulo: 'Hoje' },
  { periodo: '7dias', rotulo: '7 dias' },
  { periodo: '30dias', rotulo: '30 dias' },
  { periodo: 'mes', rotulo: 'Este mês' },
];

/** As datas ("de" e "até", no formato do campo de data) de um período de um clique. */
export function datasDoPeriodo(periodo: Exclude<Periodo, 'personalizado'>, hoje: Date): { de: string; ate: string } {
  const dia = (deslocamento: number) =>
    paraCampo(new Date(hoje.getFullYear(), hoje.getMonth(), hoje.getDate() + deslocamento));
  switch (periodo) {
    case 'tudo':
      return { de: '', ate: '' };
    case 'hoje':
      return { de: dia(0), ate: dia(0) };
    case '7dias':
      return { de: dia(-6), ate: dia(0) };
    case '30dias':
      return { de: dia(-29), ate: dia(0) };
    case 'mes':
      return { de: paraCampo(new Date(hoje.getFullYear(), hoje.getMonth(), 1)), ate: dia(0) };
  }
}

/** Qual período as datas dos filtros representam (para marcar o botão certo); outras datas = "personalizado". */
export function periodoDosFiltros(filtros: FiltrosDeEncerradas, hoje: Date): Periodo {
  const igual = Periodos.find(({ periodo }) => {
    const datas = datasDoPeriodo(periodo, hoje);
    return datas.de === filtros.de && datas.ate === filtros.ate;
  });
  return igual?.periodo ?? 'personalizado';
}

function paraCampo(data: Date): string {
  const doisDigitos = (n: number) => String(n).padStart(2, '0');
  return `${data.getFullYear()}-${doisDigitos(data.getMonth() + 1)}-${doisDigitos(data.getDate())}`;
}

export function totalDePaginas(total: number, porPagina: number): number {
  return Math.max(1, Math.ceil(total / porPagina));
}

/** Ex.: "Nenhuma demanda encerrada encontrada", "1 demanda encontrada", "1.234 demandas encontradas". */
export function textoDoTotal(total: number): string {
  if (total === 0) {
    return 'Nenhuma demanda encerrada encontrada';
  }

  return `${total.toLocaleString('pt-BR')} ${total === 1 ? 'demanda encontrada' : 'demandas encontradas'}`;
}

function lerData(texto: string): { ano: number; mes: number; dia: number } | undefined {
  const partes = /^(\d{4})-(\d{2})-(\d{2})$/.exec(texto);
  if (!partes) {
    return undefined;
  }

  const [ano, mes, dia] = [Number(partes[1]), Number(partes[2]), Number(partes[3])];
  const data = new Date(Date.UTC(ano, mes - 1, dia));
  return data.getUTCFullYear() === ano && data.getUTCMonth() === mes - 1 && data.getUTCDate() === dia
    ? { ano, mes, dia }
    : undefined;
}
