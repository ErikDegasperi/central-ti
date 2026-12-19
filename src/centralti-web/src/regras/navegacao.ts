/**
 * Para onde voltar depois de entrar (ex.: a demanda aberta pelo pop-up do app, RN-35). Só caminhos internos do painel:
 * "//exemplo.com" ou "https://exemplo.com" levariam a outro site com a aparência de um link do próprio painel.
 */
export function caminhoDeVolta(volta: string | null): string {
  return volta && volta.startsWith('/') && !volta.startsWith('//') && !volta.startsWith('/\\') ? volta : '/';
}
