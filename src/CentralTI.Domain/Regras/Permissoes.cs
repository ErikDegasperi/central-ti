using CentralTI.Domain.Entidades;

namespace CentralTI.Domain.Regras;

/// <summary>
/// Quem pode fazer o quê (especificação §2). O servidor aplica estas regras em toda operação;
/// as telas só refletem o resultado.
/// </summary>
public static class Permissoes
{
    /// <summary>
    /// Atendente = Técnico, ou Administrador com "Atende demandas: Sim" (RN-02).
    /// Recebe alertas e usa Assumir, Não pegar e Lembrar em 1 hora. A recepção nunca (RN-04).
    /// </summary>
    public static bool EhAtendente(PerfilUsuario perfil, bool atendeDemandas) =>
        perfil == PerfilUsuario.Tecnico || (perfil == PerfilUsuario.Administrador && atendeDemandas);

    /// <summary>Criar demanda: recepção e administrador; o técnico não cria.</summary>
    public static bool PodeCriarDemanda(PerfilUsuario perfil) =>
        perfil is PerfilUsuario.Recepcao or PerfilUsuario.Administrador;

    /// <summary>Devolver à fila e cancelar: recepção e administrador; o técnico não.</summary>
    public static bool PodeDevolverOuCancelar(PerfilUsuario perfil) =>
        perfil is PerfilUsuario.Recepcao or PerfilUsuario.Administrador;

    /// <summary>Cobrança das concluídas (27/10/2026): recepção e administrador; recebem também o aviso de nova cobrança.</summary>
    public static bool PodeCobrar(PerfilUsuario perfil) =>
        perfil is PerfilUsuario.Recepcao or PerfilUsuario.Administrador;

    /// <summary>
    /// Corrigir os dados de uma demanda em aberto (19/12/2026): recepção e administrador, como devolver e cancelar.
    /// O técnico não corrige; avisa a recepção.
    /// </summary>
    public static bool PodeEditar(PerfilUsuario perfil) =>
        perfil is PerfilUsuario.Recepcao or PerfilUsuario.Administrador;

    /// <summary>Concluir: a recepção e o administrador concluem qualquer demanda; o técnico, só as que assumiu.</summary>
    public static bool PodeConcluir(PerfilUsuario perfil, int usuarioId, int? responsavelId) =>
        (perfil is PerfilUsuario.Recepcao or PerfilUsuario.Administrador) || usuarioId == responsavelId;

    /// <summary>Gerenciar usuários e definir o intervalo de repetição dos alertas: só o administrador.</summary>
    public static bool PodeAdministrar(PerfilUsuario perfil) =>
        perfil == PerfilUsuario.Administrador;
}
