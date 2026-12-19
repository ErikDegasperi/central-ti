using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Http.Connections.Client;

namespace CentralTI.Desktop.Servidor;

/// <summary>
/// Como o app fala com o servidor: HTTPS, com os cookies da sessão guardados só na memória (a sessão não sobrevive
/// ao fechamento do app) e compartilhados entre a API e a conexão em tempo real.
/// </summary>
public sealed class Transporte(Uri servidor)
{
    /// <summary>Uma ação sem resposta nesse tempo vira "sem resposta do servidor", e o app confere o resultado pela chave.</summary>
    public static readonly TimeSpan TempoLimite = TimeSpan.FromSeconds(15);

    private readonly CookieContainer _cookies = new();

    public HttpClient CriarHttpClient() =>
        new(new SocketsHttpHandler
        {
            CookieContainer = _cookies,
            UseCookies = true,
            AllowAutoRedirect = false,
            SslOptions = new SslClientAuthenticationOptions { RemoteCertificateValidationCallback = ValidarCertificado },
        })
        {
            BaseAddress = servidor,
            Timeout = TempoLimite,
        };

    public void ConfigurarTempoReal(HttpConnectionOptions opcoes)
    {
        opcoes.Cookies = _cookies;
        opcoes.HttpMessageHandlerFactory = manipulador =>
        {
            if (manipulador is HttpClientHandler http)
            {
                http.ServerCertificateCustomValidationCallback = (pedido, certificado, cadeia, erros) =>
                    ValidarCertificado(pedido, certificado, cadeia, erros);
            }

            return manipulador;
        };
        opcoes.WebSocketConfiguration = websocket => websocket.RemoteCertificateValidationCallback = ValidarCertificado;
    }

    /// <summary>
    /// Validação normal do Windows (o certificado da empresa). Só no build de depuração, e só em https://localhost,
    /// aceita também o certificado de desenvolvimento do ASP.NET, que não é instalado como confiável.
    /// </summary>
    private bool ValidarCertificado(object remetente, X509Certificate? certificado, X509Chain? cadeia, SslPolicyErrors erros)
    {
        if (erros == SslPolicyErrors.None)
        {
            return true;
        }

#if DEBUG
        return servidor.IsLoopback
            && erros == SslPolicyErrors.RemoteCertificateChainErrors
            && certificado?.Subject == "CN=localhost";
#else
        return false;
#endif
    }
}
