namespace CentralTI.Domain.Entidades;

/// <summary>
/// Códigos dos tipos de evento, como a especificação os nomeia (RN-52, RN-53): é assim que o banco os grava
/// e a linha do tempo os mostra (ex.: ACEITE).
/// </summary>
public static class CodigosDeEvento
{
    public static readonly IReadOnlyDictionary<TipoEvento, string> PorTipo = new Dictionary<TipoEvento, string>
    {
        [TipoEvento.Criacao] = "CRIACAO",
        [TipoEvento.Aceite] = "ACEITE",
        [TipoEvento.NaoPegar] = "NAO_PEGAR",
        [TipoEvento.NaoConsigoPegar] = "NAO_CONSIGO_PEGAR",
        [TipoEvento.Lembrar1Hora] = "LEMBRAR_1H",
        [TipoEvento.Devolucao] = "DEVOLUCAO",
        [TipoEvento.Conclusao] = "CONCLUSAO",
        [TipoEvento.Cancelamento] = "CANCELAMENTO",
        [TipoEvento.Cobranca] = "COBRANCA",
        [TipoEvento.Edicao] = "EDICAO",
        [TipoEvento.LoginSucesso] = "LOGIN_SUCESSO",
        [TipoEvento.LoginFalha] = "LOGIN_FALHA",
        [TipoEvento.UsuarioCriado] = "USUARIO_CRIADO",
        [TipoEvento.UsuarioAlterado] = "USUARIO_ALTERADO",
        [TipoEvento.UsuarioDesativado] = "USUARIO_DESATIVADO",
        [TipoEvento.ConfiguracaoAlterada] = "CONFIGURACAO_ALTERADA",
    };

    public static string Codigo(this TipoEvento tipo) => PorTipo[tipo];
}
