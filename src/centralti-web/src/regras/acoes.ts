import type { Demanda, Sessao } from '../api/contratos';

/**
 * Botões de ação de uma demanda (WEB-03). Transferir, atribuir, reabrir e excluir não existem (§2). Corrigir os dados
 * (desde 19/12/2026) não é uma transição: fica em {@link podeCorrigir}.
 */
export type Acao = 'assumir' | 'naoPegar' | 'lembrarEm1Hora' | 'concluir' | 'devolver' | 'cancelar';

/**
 * As ações que a tela oferece, pelo perfil e pelo estado da demanda (especificação §2 e §4). É só para mostrar os
 * botões certos: o servidor confere tudo de novo e recusa o que não vale.
 * - Aguardando: o atendente assume ou responde ao alerta (RN-40); recepção e administrador cancelam.
 * - Em atendimento: o responsável, a recepção e o administrador concluem; recepção e administrador devolvem e cancelam.
 * - Concluída e Cancelada: nada (RN-10).
 */
export function acoesPermitidas(sessao: Sessao, demanda: Pick<Demanda, 'status' | 'responsavel'>): Acao[] {
  const { atender, devolverOuCancelar } = sessao.permissoes;
  const acoes: Acao[] = [];

  if (demanda.status === 'AguardandoAtendimento') {
    if (atender) {
      acoes.push('assumir', 'naoPegar', 'lembrarEm1Hora');
    }

    if (devolverOuCancelar) {
      acoes.push('cancelar');
    }
  } else if (demanda.status === 'EmAtendimento') {
    if (devolverOuCancelar || demanda.responsavel?.id === sessao.id) {
      acoes.push('concluir');
    }

    if (devolverOuCancelar) {
      acoes.push('devolver', 'cancelar');
    }
  }

  return acoes;
}

/**
 * Corrigir os dados da demanda (pedido do usuário em 19/12/2026): recepção e administrador, enquanto ela está aguardando
 * ou em atendimento. Encerrada não muda mais (RN-10).
 */
export function podeCorrigir(sessao: Sessao, demanda: Pick<Demanda, 'status'>): boolean {
  return sessao.permissoes.editar && (demanda.status === 'AguardandoAtendimento' || demanda.status === 'EmAtendimento');
}
