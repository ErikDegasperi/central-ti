using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Contracts.Demandas;

namespace CentralTI.Desktop.Servidor;

/// <summary>Assumir e as duas respostas ao alerta (RN-32).</summary>
public enum AcaoDoAlerta
{
    Assumir,
    NaoPegar,
    LembrarEm1Hora,
}

/// <summary>
/// Cliente da API, com os cookies da sessão (o mesmo <see cref="CookieContainer"/> da conexão em tempo real).
/// Antes de cada ação (POST), busca um token anti-CSRF novo: ele vale para o usuário da sessão e muda ao entrar e ao
/// sair, então nunca fica velho. Recusas viram <see cref="ErroDaApi"/>; falta de resposta, <see cref="ErroDeRede"/>.
/// </summary>
public sealed class ClienteDaCentral(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<SessaoDto> EntrarAsync(string login, string senha, CancellationToken cancelamento = default) =>
        EnviarAsync<SessaoDto>(HttpMethod.Post, RotasDeAutenticacao.Entrar, new PedidoDeLogin(login, senha), cancelamento);

    public Task SairAsync(CancellationToken cancelamento = default) =>
        EnviarAsync<object>(HttpMethod.Post, RotasDeAutenticacao.Sair, corpo: null, cancelamento);

    public Task<SessaoDto> ObterSessaoAsync(CancellationToken cancelamento = default) =>
        EnviarAsync<SessaoDto>(HttpMethod.Get, RotasDeAutenticacao.Sessao, corpo: null, cancelamento);

    /// <summary>
    /// Um link de uso único (1 minuto) que abre no navegador a sessão deste usuário e leva a <paramref name="volta"/>
    /// (ajuste de 27/10/2026). Endereço completo, no servidor do app.
    /// </summary>
    public async Task<Uri> CriarLinkDeEntradaAsync(string volta, CancellationToken cancelamento = default)
    {
        var link = await EnviarAsync<LinkDeEntradaDto>(HttpMethod.Post, RotasDeAutenticacao.LinkDeEntrada, new PedidoDeLinkDeEntrada(volta), cancelamento);
        return new Uri(http.BaseAddress!, link.Endereco);
    }

    /// <summary>
    /// A sessão ainda vale? Só um 401 diz que acabou; sem resposta ou com outro erro, presume que sim. A consulta
    /// também renova o prazo da sessão, que só conta o tempo sem uso.
    /// </summary>
    public async Task<bool> SessaoValidaAsync(CancellationToken cancelamento = default)
    {
        try
        {
            await ObterSessaoAsync(cancelamento);
            return true;
        }
        catch (ErroDaApi erro)
        {
            return erro.Status != (int)HttpStatusCode.Unauthorized;
        }
        catch (ErroDeRede)
        {
            return true;
        }
    }

    /// <summary>
    /// Executa a ação sobre a demanda. <paramref name="chaveIdempotencia"/>: nova a cada clique; o servidor aplica uma
    /// vez só cada chave (RN-14), e é por ela que o app confere uma ação que ficou sem resposta (RN-48).
    /// </summary>
    public Task<DemandaDto> ExecutarAsync(
        int numero, AcaoDoAlerta acao, string chaveIdempotencia, CancellationToken cancelamento = default) =>
        acao == AcaoDoAlerta.Assumir
            ? EnviarAsync<DemandaDto>(HttpMethod.Post, RotasDeDemandas.Assumir(numero), new PedidoDeAssumir(chaveIdempotencia), cancelamento)
            : EnviarAsync<DemandaDto>(HttpMethod.Post, RotaDaResposta(numero, acao), new PedidoDeRespostaAoAlerta(chaveIdempotencia), cancelamento);

    /// <summary>As duas listas (aguardando e em atendimento): o resumo de cada (re)conexão (RN-45, RN-46).</summary>
    public Task<FilaDto> ObterFilaAsync(CancellationToken cancelamento = default) =>
        EnviarAsync<FilaDto>(HttpMethod.Get, RotasDeDemandas.Fila, corpo: null, cancelamento);

    public Task<DemandaDto> ObterDemandaAsync(int numero, CancellationToken cancelamento = default) =>
        EnviarAsync<DemandaDto>(HttpMethod.Get, RotasDeDemandas.Demanda(numero), corpo: null, cancelamento);

    /// <summary>
    /// A ação enviada com esta chave foi registrada? Nulo se não foi (RN-48: conferir em vez de reenviar).
    /// </summary>
    public async Task<AcaoRegistradaDto?> ConsultarAcaoAsync(int numero, string chaveIdempotencia, CancellationToken cancelamento = default)
    {
        try
        {
            return await EnviarAsync<AcaoRegistradaDto>(HttpMethod.Get, RotasDeDemandas.Acao(numero, chaveIdempotencia), corpo: null, cancelamento);
        }
        catch (ErroDaApi erro) when (erro.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private static string RotaDaResposta(int numero, AcaoDoAlerta acao) => acao switch
    {
        AcaoDoAlerta.NaoPegar => RotasDeDemandas.NaoPegar(numero),
        AcaoDoAlerta.LembrarEm1Hora => RotasDeDemandas.LembrarEm1Hora(numero),
        _ => throw new ArgumentOutOfRangeException(nameof(acao), acao, null),
    };

    private async Task<T> EnviarAsync<T>(HttpMethod metodo, string rota, object? corpo, CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(metodo, rota);
        pedido.Headers.Accept.ParseAdd("application/json");
        if (metodo != HttpMethod.Get)
        {
            pedido.Headers.Add(RotasDeAutenticacao.CabecalhoCsrf, await ObterTokenAsync(cancelamento));
            // POST sem corpo vai como {}: as rotas com corpo opcional só aceitam JSON.
            pedido.Content = JsonContent.Create(corpo ?? new object(), options: Json);
        }

        using var resposta = await ResponderAsync(pedido, cancelamento);
        if (!resposta.IsSuccessStatusCode)
        {
            throw await LerErroAsync(resposta, cancelamento);
        }

        return resposta.StatusCode == HttpStatusCode.NoContent
            ? default!
            : (await resposta.Content.ReadFromJsonAsync<T>(Json, cancelamento))!;
    }

    private async Task<string> ObterTokenAsync(CancellationToken cancelamento)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, RotasDeAutenticacao.Csrf);
        using var resposta = await ResponderAsync(pedido, cancelamento);
        if (!resposta.IsSuccessStatusCode)
        {
            throw await LerErroAsync(resposta, cancelamento);
        }

        return (await resposta.Content.ReadFromJsonAsync<TokenCsrfDto>(Json, cancelamento))!.Token;
    }

    private async Task<HttpResponseMessage> ResponderAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
    {
        try
        {
            return await http.SendAsync(pedido, cancelamento);
        }
        catch (HttpRequestException erro)
        {
            // Certificado recusado (o PC não confia no da empresa): o servidor respondeu, mas a conexão não é segura.
            throw new ErroDeRede(certificadoRecusado: erro.HttpRequestError == HttpRequestError.SecureConnectionError);
        }
        catch (TaskCanceledException) when (!cancelamento.IsCancellationRequested)
        {
            throw new ErroDeRede(); // tempo esgotado
        }
    }

    private static async Task<ErroDaApi> LerErroAsync(HttpResponseMessage resposta, CancellationToken cancelamento)
    {
        Problema? problema = null;
        try
        {
            problema = await resposta.Content.ReadFromJsonAsync<Problema>(Json, cancelamento);
        }
        catch (JsonException)
        {
            // resposta sem corpo JSON
        }

        var status = (int)resposta.StatusCode;
        return new ErroDaApi(
            status,
            problema?.Detail ?? problema?.Title ?? MensagemPadrao(status),
            problema?.Errors ?? new Dictionary<string, string[]>());
    }

    private static string MensagemPadrao(int status) => status switch
    {
        400 => "Confira os dados informados.",
        401 => "Sessão encerrada. Entre novamente.",
        403 => "Sem permissão para esta ação.",
        404 => "Não encontrado.",
        _ => $"O servidor não conseguiu atender ao pedido (código {status}).",
    };

    private sealed record Problema(string? Title, string? Detail, Dictionary<string, string[]>? Errors);
}

/// <summary>Recusa da API (ProblemDetails): a mensagem para mostrar e, se houver, os erros por campo.</summary>
public sealed class ErroDaApi(int status, string mensagem, IReadOnlyDictionary<string, string[]> erros) : Exception(mensagem)
{
    public int Status { get; } = status;

    public IReadOnlyDictionary<string, string[]> Erros { get; } = erros;
}

/// <summary>
/// O servidor não respondeu (rede caída, servidor fora do ar, tempo esgotado). Numa ação, o resultado é desconhecido:
/// ela pode ter sido aplicada. Nada é reenviado: o app confere pela chave se ela foi registrada (RN-48).
/// Com <paramref name="certificadoRecusado"/>, a conexão segura falhou (Etapa 13): o caso típico de um PC que ainda não
/// confia no certificado da empresa, que a tela de entrada explica.
/// </summary>
public sealed class ErroDeRede(bool certificadoRecusado = false)
    : Exception(certificadoRecusado ? CertificadoNaoConfiavel : "Sem resposta do servidor.")
{
    public const string CertificadoNaoConfiavel =
        "O certificado do servidor não é confiável neste computador. Avise a TI: o certificado da empresa precisa estar instalado no PC.";

    public bool CertificadoRecusado => certificadoRecusado;
}
