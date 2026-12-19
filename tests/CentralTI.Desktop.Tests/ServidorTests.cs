using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using CentralTI.Desktop.Servidor;

namespace CentralTI.Desktop.Tests;

/// <summary>
/// O cliente HTTP do app contra um servidor falso (o fluxo com a API real está nos testes de integração, pasta
/// Desktop) e a leitura da configuração.
/// </summary>
public sealed class ServidorTests : IDisposable
{
    private readonly string _pasta = Directory.CreateTempSubdirectory("centralti-testes-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Busca_um_token_csrf_novo_antes_de_cada_acao_e_nunca_na_leitura()
    {
        // O token vale para o usuário da sessão e muda ao entrar e ao sair: buscar antes de cada ação o mantém válido.
        var servidor = new ServidorFalso();
        var cliente = new ClienteDaCentral(servidor.Cliente());

        await cliente.ExecutarAsync(3, AcaoDoAlerta.Assumir, "chave-1", Cancelamento);
        await cliente.ExecutarAsync(3, AcaoDoAlerta.NaoPegar, "chave-2", Cancelamento);
        await cliente.ObterSessaoAsync(Cancelamento);

        Assert.Equal(
            [
                ("GET", "/api/autenticacao/csrf", null, null),
                ("POST", "/api/demandas/3/assumir", "token-1", """{"chaveIdempotencia":"chave-1"}"""),
                ("GET", "/api/autenticacao/csrf", null, null),
                ("POST", "/api/demandas/3/nao-pegar", "token-2", """{"chaveIdempotencia":"chave-2"}"""),
                ("GET", "/api/autenticacao/sessao", null, null),
            ],
            servidor.Pedidos);
    }

    [Theory]
    [InlineData(AcaoDoAlerta.LembrarEm1Hora, "/api/demandas/8/lembrar-em-1-hora")]
    public async Task Cada_resposta_ao_alerta_vai_para_a_sua_rota(AcaoDoAlerta acao, string rota)
    {
        var servidor = new ServidorFalso();
        await new ClienteDaCentral(servidor.Cliente()).ExecutarAsync(8, acao, "c", Cancelamento);
        Assert.Equal(rota, servidor.Pedidos[^1].Rota);
    }

    [Fact]
    public async Task Sair_sem_corpo_vai_como_objeto_vazio()
    {
        // As rotas com corpo opcional só aceitam JSON (um POST sem corpo receberia 415).
        var servidor = new ServidorFalso { Resposta = _ => new HttpResponseMessage(HttpStatusCode.NoContent) };
        await new ClienteDaCentral(servidor.Cliente()).SairAsync(Cancelamento);
        Assert.Equal(("POST", "/api/autenticacao/sair", "token-1", "{}"), servidor.Pedidos[^1]);
    }

    [Fact]
    public async Task Recusa_vira_erro_com_a_mensagem_e_os_erros_por_campo_do_servidor()
    {
        var servidor = new ServidorFalso
        {
            Resposta = _ => Problema(HttpStatusCode.Conflict, """{"title":"Operação recusada","detail":"Esta demanda já foi assumida por Ana."}"""),
        };
        var erro = await Assert.ThrowsAsync<ErroDaApi>(() =>
            new ClienteDaCentral(servidor.Cliente()).ExecutarAsync(1, AcaoDoAlerta.Assumir, "c", Cancelamento));
        Assert.Equal((409, "Esta demanda já foi assumida por Ana."), (erro.Status, erro.Message));

        servidor.Resposta = _ => Problema(HttpStatusCode.BadRequest, """{"title":"Dados inválidos.","errors":{"login":["Informe o login."]}}""");
        erro = await Assert.ThrowsAsync<ErroDaApi>(() => new ClienteDaCentral(servidor.Cliente()).EntrarAsync("", "x", Cancelamento));
        Assert.Equal(["Informe o login."], erro.Erros["login"]);
    }

    [Fact]
    public async Task Sem_resposta_do_servidor_vira_erro_de_rede()
    {
        // RN-48: o resultado é desconhecido; quem chama decide (nada é reenviado sozinho).
        var servidor = new ServidorFalso { Resposta = _ => throw new HttpRequestException("rede caída") };
        await Assert.ThrowsAsync<ErroDeRede>(() =>
            new ClienteDaCentral(servidor.Cliente()).ExecutarAsync(1, AcaoDoAlerta.Assumir, "c", Cancelamento));

        using var lento = new HttpClient(new ServidorFalso { Atraso = TimeSpan.FromSeconds(5) })
        {
            BaseAddress = new Uri("https://central"),
            Timeout = TimeSpan.FromMilliseconds(100),
        };
        await Assert.ThrowsAsync<ErroDeRede>(() => new ClienteDaCentral(lento).ObterSessaoAsync(Cancelamento));
    }

    [Fact]
    public async Task Certificado_recusado_vira_erro_de_rede_que_diz_isso()
    {
        // Etapa 13: o PC que não confia no certificado da empresa ouve que é o certificado, e não "confira a rede".
        var servidor = new ServidorFalso
        {
            Resposta = _ => throw new HttpRequestException(HttpRequestError.SecureConnectionError, "certificado"),
        };
        var erro = await Assert.ThrowsAsync<ErroDeRede>(() => new ClienteDaCentral(servidor.Cliente()).EntrarAsync("ana", "x", Cancelamento));
        Assert.True(erro.CertificadoRecusado);
        Assert.Equal(ErroDeRede.CertificadoNaoConfiavel, erro.Message);

        servidor.Resposta = _ => throw new HttpRequestException(HttpRequestError.ConnectionError, "rede caída");
        erro = await Assert.ThrowsAsync<ErroDeRede>(() => new ClienteDaCentral(servidor.Cliente()).EntrarAsync("ana", "x", Cancelamento));
        Assert.False(erro.CertificadoRecusado);
    }

    [Fact]
    public async Task So_um_401_diz_que_a_sessao_acabou()
    {
        var servidor = new ServidorFalso { Resposta = _ => Problema(HttpStatusCode.Unauthorized, "{}") };
        Assert.False(await new ClienteDaCentral(servidor.Cliente()).SessaoValidaAsync(Cancelamento));

        servidor.Resposta = _ => Problema(HttpStatusCode.InternalServerError, "{}");
        Assert.True(await new ClienteDaCentral(servidor.Cliente()).SessaoValidaAsync(Cancelamento));

        servidor.Resposta = _ => throw new HttpRequestException("rede caída");
        Assert.True(await new ClienteDaCentral(servidor.Cliente()).SessaoValidaAsync(Cancelamento));
    }

    [Fact]
    public void Configuracao_le_o_endereco_do_servidor_e_monta_o_da_demanda()
    {
        // RN-35: o clique no pop-up abre https://<servidor>/demandas/{n}.
        Gravar("""{ "servidor": "https://central.empresa.local:8443/qualquer/coisa" }""");

        var configuracao = ConfiguracaoDoApp.Ler(_pasta);

        Assert.Equal(new Uri("https://central.empresa.local:8443/"), configuracao.Servidor);
        Assert.Equal(new Uri("https://central.empresa.local:8443/demandas/12"), configuracao.EnderecoDaDemanda(12));
    }

    [Theory]
    [InlineData("""{ "servidor": "http://central.empresa.local" }""", "https://")]
    [InlineData("""{ "servidor": "central.empresa.local" }""", "https://")]
    [InlineData("""{ }""", "https://")]
    [InlineData("""servidor = https://central""", "formato esperado")]
    public void Configuracao_invalida_diz_o_que_corrigir(string conteudo, string trecho)
    {
        Gravar(conteudo);
        var erro = Assert.Throws<ConfiguracaoInvalidaException>(() => ConfiguracaoDoApp.Ler(_pasta));
        Assert.Contains(trecho, erro.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Sem_o_arquivo_de_configuracao_diz_qual_falta()
    {
        var erro = Assert.Throws<ConfiguracaoInvalidaException>(() => ConfiguracaoDoApp.Ler(_pasta));
        Assert.Contains(ConfiguracaoDoApp.NomeDoArquivo, erro.Message, StringComparison.Ordinal);
    }

    private void Gravar(string conteudo) => File.WriteAllText(Path.Combine(_pasta, ConfiguracaoDoApp.NomeDoArquivo), conteudo);

    private static HttpResponseMessage Problema(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/problem+json") };

    /// <summary>
    /// Registra os pedidos (método, rota, token anti-CSRF, corpo). O token muda a cada GET .../csrf ("token-1",
    /// "token-2"...); as demais rotas respondem <see cref="Resposta"/> (por padrão, 200 com uma demanda vazia).
    /// </summary>
    private sealed class ServidorFalso : HttpMessageHandler
    {
        private int _tokens;

        public List<(string Metodo, string Rota, string? Token, string? Corpo)> Pedidos { get; } = [];

        public Func<HttpRequestMessage, HttpResponseMessage> Resposta { get; set; } =
            _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };

        public TimeSpan Atraso { get; init; }

        public HttpClient Cliente() => new(this, disposeHandler: false) { BaseAddress = new Uri("https://central") };

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken cancelamento)
        {
            await Task.Delay(Atraso, cancelamento);
            var token = pedido.Headers.TryGetValues("X-CSRF-TOKEN", out var valores) ? valores.Single() : null;
            var corpo = pedido.Content is null ? null : await pedido.Content.ReadAsStringAsync(cancelamento);
            Pedidos.Add((pedido.Method.Method, pedido.RequestUri!.AbsolutePath, token, corpo));
            return pedido.RequestUri.AbsolutePath == "/api/autenticacao/csrf"
                ? new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"token":"token-{{++_tokens}}"}""", Encoding.UTF8, "application/json"),
                }
                : Resposta(pedido);
        }
    }
}
