import type { Perfil, Status } from '../api/contratos';

export const RotuloDoStatus: Record<Status, string> = {
  AguardandoAtendimento: 'Aguardando atendimento',
  EmAtendimento: 'Em atendimento',
  Concluida: 'Concluída',
  Cancelada: 'Cancelada',
};

export const RotuloDoPerfil: Record<Perfil, string> = {
  Recepcao: 'Recepção',
  Tecnico: 'Técnico',
  Administrador: 'Administrador',
};

/**
 * Horário do servidor (UTC) no fuso do navegador, sempre absoluto ("19/10/2026 14:05"). Nada de "há 3 minutos" medido
 * pelo relógio do PC, que pode estar errado (RN-07). A espera no quadro (19/12/2026) mostra a duração ao lado do horário,
 * medida pelo relógio do servidor (regras/espera.ts).
 */
export function formatarHorario(iso: string, fuso?: string): string {
  return new Intl.DateTimeFormat('pt-BR', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
    timeZone: fuso,
  }).format(new Date(iso));
}

export function formatarHora(iso: string, fuso?: string): string {
  return new Intl.DateTimeFormat('pt-BR', { hour: '2-digit', minute: '2-digit', timeZone: fuso }).format(new Date(iso));
}
