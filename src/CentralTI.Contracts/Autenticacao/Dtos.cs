namespace CentralTI.Contracts.Autenticacao;

/// <summary>
/// <see cref="ManterConectado"/> (painel web, ajuste de 26/10/2026): a sessão sobrevive ao fechamento do navegador e
/// dura 30 dias sem uso; sem ele, acaba ao fechar o navegador ou depois de 12 h sem uso.
/// </summary>
public sealed record PedidoDeLogin(string? Login, string? Senha, bool ManterConectado = false);

public sealed record TokenCsrfDto(string Token);

/// <summary><see cref="Volta"/>: o caminho do painel para onde o link leva (ex.: "/demandas/7"); só caminhos internos.</summary>
public sealed record PedidoDeLinkDeEntrada(string? Volta);

/// <summary><see cref="Endereco"/>: relativo ao servidor (ex.: "/api/autenticacao/entrar-por-link?codigo=…").</summary>
public sealed record LinkDeEntradaDto(string Endereco);

/// <summary>Usuário da sessão. <see cref="Perfil"/>: "Recepcao", "Tecnico" ou "Administrador".</summary>
public sealed record SessaoDto(int Id, string Nome, string Login, string Perfil, bool AtendeDemandas, PermissoesDto Permissoes);

/// <summary>
/// O que o perfil permite, calculado no servidor, para as telas decidirem o que mostrar.
/// O servidor confere de novo em cada ação. Concluir depende da demanda (o técnico só conclui as suas).
/// </summary>
/// <param name="Editar">Corrigir os dados de uma demanda em aberto (desde 19/12/2026).</param>
public sealed record PermissoesDto(bool CriarDemanda, bool Atender, bool DevolverOuCancelar, bool Administrar, bool Editar);
