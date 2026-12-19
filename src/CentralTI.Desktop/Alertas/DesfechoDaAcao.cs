using System.Globalization;
using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Desktop.Servidor;

namespace CentralTI.Desktop.Alertas;

public enum FimDoPopup
{
    /// <summary>Fecha na hora (Não pegar e Lembrar em 1 hora aceitos: RN-18, RN-20).</summary>
    FecharJa,

    /// <summary>Mostra a mensagem e fecha sozinho depois de <see cref="DesfechoDaAcao.TempoDaMensagem"/>.</summary>
    FecharDepoisDaMensagem,

    /// <summary>Continua aberto com os botões, para tentar de novo.</summary>
    ManterAberto,
}

/// <summary>
/// O que o pop-up faz com a resposta do servidor a uma ação. O app só mostra o resultado depois da resposta (RN-36);
/// se a resposta se perder, o resultado vem da conferência pela chave de idempotência, sem reenviar (RN-48).
/// </summary>
/// <param name="Aceita">O servidor aplicou a ação.</param>
public sealed record DesfechoDaAcao(string? Mensagem, FimDoPopup Fim, bool Aceita = false)
{
    public static readonly TimeSpan TempoDaMensagem = TimeSpan.FromSeconds(4);

    /// <summary>O que o pop-up diz enquanto confere o resultado de uma ação que ficou sem resposta.</summary>
    public const string Conferindo = "Sem resposta do servidor. Conferindo o resultado, sem enviar de novo…";

    public const string NaoRegistrada = "A ação não chegou a ser registrada. Tente de novo.";

    public const string Indisponivel = "Esta demanda não está mais disponível.";

    public const string SessaoTerminou = "Sua sessão terminou. Entre de novo.";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static DesfechoDaAcao Sucesso(AcaoDoAlerta acao, int numero) => acao == AcaoDoAlerta.Assumir
        ? new(string.Create(PtBr, $"Você assumiu a demanda #{numero}."), FimDoPopup.FecharDepoisDaMensagem, Aceita: true)
        : new(null, FimDoPopup.FecharJa, Aceita: true);

    /// <summary>
    /// Recusas pelo estado da demanda ou pela permissão (409, 404, 403) mostram o motivo do servidor e fecham: ex.
    /// "Esta demanda já foi assumida por {nome}." (RN-22) ou "Esta demanda não está mais disponível." (RN-26).
    /// Outros erros mantêm o pop-up para tentar de novo.
    /// </summary>
    public static DesfechoDaAcao Recusa(ErroDaApi erro) => erro.Status switch
    {
        (int)HttpStatusCode.Unauthorized => new(SessaoTerminou, FimDoPopup.FecharJa),
        (int)HttpStatusCode.Conflict or (int)HttpStatusCode.NotFound or (int)HttpStatusCode.Forbidden =>
            new(erro.Message, FimDoPopup.FecharDepoisDaMensagem),
        _ => new(erro.Message, FimDoPopup.ManterAberto),
    };

    /// <summary>
    /// A conferência mostrou que a ação não foi registrada (RN-48): o que fazer depende de como a demanda está agora.
    /// Ainda aguardando, o técnico pode tentar de novo; fora da fila, o motivo, e o pop-up fecha (RN-22, RN-26).
    /// </summary>
    public static DesfechoDaAcao NaoRegistradaComADemanda(DemandaDto demanda) => demanda.Status switch
    {
        CentralDeAlertas.Aguardando => new(NaoRegistrada, FimDoPopup.ManterAberto),
        "EmAtendimento" when demanda.Responsavel is { } responsavel =>
            new($"Esta demanda já foi assumida por {responsavel.Nome}.", FimDoPopup.FecharDepoisDaMensagem),
        _ => new(Indisponivel, FimDoPopup.FecharDepoisDaMensagem),
    };
}
