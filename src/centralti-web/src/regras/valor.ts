/**
 * O valor do chamado digitado em reais, do jeito brasileiro ("1.234,56", "150", "150,5", "R$ 80,00"): o número, `null`
 * se o campo está vazio (o valor é opcional), ou `undefined` se o texto não é um valor (negativo, letras, mais de 2
 * casas). O servidor confere de novo, inclusive o máximo.
 */
export function lerValor(texto: string): number | null | undefined {
  let numero = texto.replace(/R\$/i, '').replace(/\s/g, '');
  if (numero === '') {
    return null;
  }

  if (numero.includes(',')) {
    numero = numero.replace(/\./g, '').replace(',', '.'); // vírgula para os centavos; pontos separam os milhares
  } else if (/^\d{1,3}(\.\d{3})+$/.test(numero)) {
    numero = numero.replace(/\./g, ''); // "1.234" é mil duzentos e trinta e quatro
  }

  return /^\d+(\.\d{1,2})?$/.test(numero) ? Number(numero) : undefined;
}

/** Ex.: "R$ 1.234,50". */
export function formatarValor(valor: number): string {
  return new Intl.NumberFormat('pt-BR', { style: 'currency', currency: 'BRL' }).format(valor);
}
