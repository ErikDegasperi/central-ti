namespace CentralTI.Domain.Entidades;

/// <summary>Tipos de evento do histórico (somente acréscimo).</summary>
public enum TipoEvento
{
    // Da demanda
    Criacao,
    Aceite,
    NaoPegar,

    /// <summary>Fora de uso desde 26/10/2026 (a ação saiu); os eventos antigos continuam no histórico.</summary>
    NaoConsigoPegar,

    Lembrar1Hora,
    Devolucao,
    Conclusao,
    Cancelamento,

    /// <summary>A recepção mudou a etapa da cobrança da demanda concluída (desde 27/10/2026).</summary>
    Cobranca,

    /// <summary>A recepção ou o administrador corrigiu os dados da demanda em aberto (desde 19/12/2026).</summary>
    Edicao,

    // Administrativos
    LoginSucesso,
    LoginFalha,
    UsuarioCriado,
    UsuarioAlterado,
    UsuarioDesativado,
    ConfiguracaoAlterada,
}
