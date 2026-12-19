import type { EtapaDaCobranca, NovaCobranca, Sessao } from '../api/contratos';

/**
 * As colunas da tela de cobranças, na ordem do trabalho da recepção (pedido do usuário em 27/10/2026). "Fiz cobrança"
 * saiu no mesmo dia, a pedido do usuário; o rótulo fica só para os eventos antigos da linha do tempo.
 */
export const EtapasDaCobranca: readonly EtapaDaCobranca[] = ['ACobrar', 'CobrancaRealizada'];

export const RotuloDaEtapa: Record<EtapaDaCobranca | 'CobrancaFeita', string> = {
  ACobrar: 'A cobrar',
  CobrancaFeita: 'Fiz cobrança',
  CobrancaRealizada: 'Cobrança realizada',
};

/** Os botões de cada cartão: avançar para a próxima etapa e, para corrigir um engano, voltar para a anterior. */
export function movimentosDaCobranca(etapa: EtapaDaCobranca): { para: EtapaDaCobranca; rotulo: string; avanca: boolean }[] {
  const indice = EtapasDaCobranca.indexOf(etapa);
  const proxima = EtapasDaCobranca[indice + 1];
  const anterior = EtapasDaCobranca[indice - 1];
  return [
    ...(proxima ? [{ para: proxima, rotulo: RotuloDaEtapa[proxima], avanca: true }] : []),
    ...(anterior ? [{ para: anterior, rotulo: `Voltar para ${RotuloDaEtapa[anterior]}`, avanca: false }] : []),
  ];
}

/** O aviso de nova cobrança vai para quem cobra (recepção e administrador), menos para quem acabou de concluir. */
export function deveAvisarCobranca(sessao: Sessao, aviso: NovaCobranca): boolean {
  return sessao.permissoes.devolverOuCancelar && aviso.concluidaPorId !== sessao.id;
}
