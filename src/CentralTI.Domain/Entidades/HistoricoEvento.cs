namespace CentralTI.Domain.Entidades;

/// <summary>Evento do histórico. Somente acréscimo: o banco recusa alteração e exclusão.</summary>
public class HistoricoEvento
{
    public const int TamanhoMaximoChaveIdempotencia = 100;

    public long Id { get; set; }

    /// <summary>Nulo nos eventos administrativos.</summary>
    public int? DemandaId { get; set; }

    public TipoEvento Tipo { get; set; }

    /// <summary>
    /// Nulo quando o autor é o próprio sistema (ex.: agendador) ou desconhecido (login inexistente).
    /// Nos eventos de login, é a conta da tentativa.
    /// </summary>
    public int? UsuarioId { get; set; }

    /// <summary>Nome do autor no momento do evento ("Sistema" ou "Anônimo" quando não há usuário).</summary>
    public required string UsuarioNome { get; set; }

    /// <summary>Perfil do autor no momento do evento.</summary>
    public PerfilUsuario? UsuarioPerfil { get; set; }

    /// <summary>Data e hora do relógio do servidor.</summary>
    public DateTimeOffset OcorridoEm { get; set; }

    public StatusDemanda? StatusAnterior { get; set; }

    public StatusDemanda? StatusNovo { get; set; }

    /// <summary>Informações relevantes da ação, em JSON (objeto).</summary>
    public string Dados { get; set; } = "{}";

    /// <summary>Impede registrar duas vezes a mesma ação reenviada após uma reconexão.</summary>
    public string? ChaveIdempotencia { get; set; }
}
