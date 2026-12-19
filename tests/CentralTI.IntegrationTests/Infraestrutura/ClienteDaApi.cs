using System.Net;
using System.Net.Http.Json;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Entidades;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Cliente HTTPS da API que guarda cookies (sessão e anti-CSRF) e segue o fluxo que o painel e o app usarão:
/// antes de cada POST, busca um token anti-CSRF válido para o usuário atual. Os mesmos cookies servem à conexão
/// em tempo real (<see cref="ConexaoDeTeste"/>).
/// </summary>
public sealed class ClienteDaApi(HttpClient http, CookieContainer cookies) : IDisposable
{
    public static readonly Uri Endereco = new("https://localhost");

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public HttpClient Http => http;

    public CookieContainer Cookies => cookies;

    /// <summary>HTTPS: os cookies são "Secure" e não seriam enviados por HTTP. Sem seguir redirecionamentos.</summary>
    public static ClienteDaApi Criar(WebApplicationFactory<Program> fabrica)
    {
        var cookies = new CookieContainer();
        return new(fabrica.CreateDefaultClient(Endereco, new CookieContainerHandler(cookies)), cookies);
    }

    public async Task<string> ObterTokenCsrfAsync() =>
        (await http.GetFromJsonAsync<TokenCsrfDto>(RotasDeAutenticacao.Csrf, Cancelamento))!.Token;

    /// <summary>
    /// Cria um usuário do perfil indicado (direto no banco) e devolve um cliente já com a sessão dele.
    /// </summary>
    public static async Task<SessaoDeTeste> EntrarComoNovoAsync(
        WebApplicationFactory<Program> fabrica, string conexao, PerfilUsuario perfil, bool atendeDemandas = false, string? nome = null)
    {
        var usuario = await UsuariosDeTeste.CriarAsync(conexao, perfil, atendeDemandas, nome: nome);
        var cliente = Criar(fabrica);
        await cliente.EntrarComSucessoAsync(usuario.Login);
        return new SessaoDeTeste(usuario, cliente);
    }

    /// <summary>POST com corpo JSON; <paramref name="tokenCsrf"/>: "" busca um token novo; nulo envia sem token.</summary>
    public Task<HttpResponseMessage> PostarAsync(string rota, object? corpo, string? tokenCsrf = "") =>
        EnviarAsync(HttpMethod.Post, rota, corpo, tokenCsrf);

    public Task<HttpResponseMessage> PutAsync(string rota, object? corpo) =>
        EnviarAsync(HttpMethod.Put, rota, corpo, tokenCsrf: "");

    public Task<HttpResponseMessage> GetAsync(string rota) => http.GetAsync(rota, Cancelamento);

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string rota, object? corpo, string? tokenCsrf = "")
    {
        using var pedido = new HttpRequestMessage(metodo, rota);
        if (corpo is not null)
        {
            pedido.Content = JsonContent.Create(corpo);
        }

        if (tokenCsrf is not null)
        {
            pedido.Headers.Add(RotasDeAutenticacao.CabecalhoCsrf, tokenCsrf.Length > 0 ? tokenCsrf : await ObterTokenCsrfAsync());
        }

        return await http.SendAsync(pedido, Cancelamento);
    }

    public Task<HttpResponseMessage> EntrarAsync(string login, string senha = UsuariosDeTeste.Senha) =>
        PostarAsync(RotasDeAutenticacao.Entrar, new PedidoDeLogin(login, senha));

    public async Task EntrarComSucessoAsync(string login)
    {
        using var resposta = await EntrarAsync(login);
        resposta.EnsureSuccessStatusCode();
    }

    public Task<HttpResponseMessage> SairAsync() => PostarAsync(RotasDeAutenticacao.Sair, corpo: null);

    public Task<HttpResponseMessage> ObterSessaoAsync() => http.GetAsync(RotasDeAutenticacao.Sessao, Cancelamento);

    /// <summary>Lê o corpo JSON de uma resposta que precisa ter dado certo.</summary>
    public static async Task<T> LerAsync<T>(HttpResponseMessage resposta)
    {
        if (!resposta.IsSuccessStatusCode)
        {
            Assert.Fail($"Resposta {(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync(Cancelamento)}");
        }

        return (await resposta.Content.ReadFromJsonAsync<T>(Cancelamento))!;
    }

    /// <summary>O cabeçalho Set-Cookie do cookie indicado, ou nulo.</summary>
    public static string? SetCookie(HttpResponseMessage resposta, string nomeDoCookie) =>
        resposta.Headers.TryGetValues("Set-Cookie", out var valores)
            ? valores.FirstOrDefault(v => v.StartsWith(nomeDoCookie + "=", StringComparison.Ordinal))
            : null;

    public void Dispose() => http.Dispose();
}

/// <summary>Um usuário de teste com a sessão aberta num cliente.</summary>
public sealed record SessaoDeTeste(Usuario Usuario, ClienteDaApi Cliente) : IDisposable
{
    public void Dispose() => Cliente.Dispose();
}
