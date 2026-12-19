import type { Demanda, Sessao } from '../api/contratos';
import { acoesPermitidas, type Acao } from './acoes';

/** Os lugares do quadro da fila onde um cartão pode ser solto (ajuste de 26/10/2026). */
export type Destino = 'aguardando' | 'emAtendimento' | 'concluidas' | 'lixeira';

/**
 * A ação de soltar a demanda no destino, ou nada se ali não vale. É só o atalho dos mesmos botões (§2): assumir
 * (aguardando → em atendimento), devolver (em atendimento → aguardando), concluir (em atendimento → concluídas) e
 * cancelar (lixeira; o histórico fica guardado, sem exclusão). O servidor confere tudo de novo.
 */
export function acaoDoArraste(sessao: Sessao, demanda: Pick<Demanda, 'status' | 'responsavel'>, destino: Destino): Acao | undefined {
  const permitidas = acoesPermitidas(sessao, demanda);
  const pretendida: Acao | undefined =
    destino === 'lixeira'
      ? 'cancelar'
      : demanda.status === 'AguardandoAtendimento' && destino === 'emAtendimento'
        ? 'assumir'
        : demanda.status === 'EmAtendimento' && destino === 'aguardando'
          ? 'devolver'
          : demanda.status === 'EmAtendimento' && destino === 'concluidas'
            ? 'concluir'
            : undefined;
  return pretendida && permitidas.includes(pretendida) ? pretendida : undefined;
}

/** Dá para arrastar o cartão para algum lugar? (Senão ele nem fica arrastável.) */
export function podeArrastar(sessao: Sessao, demanda: Pick<Demanda, 'status' | 'responsavel'>): boolean {
  return (['aguardando', 'emAtendimento', 'concluidas', 'lixeira'] as const).some((d) => acaoDoArraste(sessao, demanda, d));
}

/** O início do dia de hoje no fuso do navegador, em ISO (para "Concluídas hoje"). */
export function inicioDeHoje(agora: Date = new Date()): string {
  return new Date(agora.getFullYear(), agora.getMonth(), agora.getDate()).toISOString();
}
