using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Historico;

/// <summary>Autor de um evento do histórico, com nome e perfil no momento do evento (RN-54).</summary>
public sealed record Autor(int? Id, string Nome, PerfilUsuario? Perfil)
{
    /// <summary>O próprio sistema (ex.: comando de implantação, agendador).</summary>
    public static readonly Autor Sistema = new(null, "Sistema", null);

    /// <summary>Tentativa de login com um login que não existe.</summary>
    public static readonly Autor Anonimo = new(null, "Anônimo", null);

    public static Autor De(Usuario usuario) => new(usuario.Id, usuario.Nome, usuario.Perfil);
}
