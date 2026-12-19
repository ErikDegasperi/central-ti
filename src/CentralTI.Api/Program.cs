using CentralTI.Api.Autenticacao;
using CentralTI.Api.Comandos;
using CentralTI.Api.Configuracoes;
using CentralTI.Api.Demandas;
using CentralTI.Api.Painel;
using CentralTI.Api.Realtime;
using CentralTI.Api.Usuarios;
using CentralTI.Application.Autenticacao;
using CentralTI.Application.Configuracoes;
using CentralTI.Application.Demandas;
using CentralTI.Application.Usuarios;
using CentralTI.Infrastructure;
using CentralTI.Infrastructure.Persistence;
using Microsoft.Extensions.Hosting.WindowsServices;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    // Como serviço do Windows (Etapa 13), a pasta atual é a System32: os arquivos (appsettings, wwwroot) ficam ao lado
    // do executável.
    ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : null,
});

// Serviço do Windows: início e parada pelo Windows, e avisos e erros no Visualizador de Eventos (origem "CentralTI",
// em appsettings.json, Logging:EventLog). Fora de um serviço, nada muda.
builder.Services.AddWindowsService(opcoes => opcoes.ServiceName = "CentralTI");

builder.Services.AdicionarInfraestrutura(provedor =>
    ObterConexao(provedor.GetRequiredService<IConfiguration>()));
builder.Services.AddScoped<ServicoDeAutenticacao>();
builder.Services.AddScoped<ServicoDeUsuarios>();
builder.Services.AddScoped<ServicoDeDemandas>();
builder.Services.AddScoped<ServicoDeConfiguracao>();
builder.Services.AddProblemDetails();
builder.Services.AdicionarSeguranca();
builder.Services.AdicionarProtecaoDeDados();
builder.Services.AdicionarTempoReal();

var app = builder.Build();

// Falha rápida: sem conexão configurada o servidor não sobe (a mensagem não expõe valores).
_ = ObterConexao(app.Configuration);
ProtecaoDeDados.ExigirEmProducao(app.Environment, app.Configuration);

// Comando de implantação: cria um administrador (ex.: o primeiro) e encerra, sem subir o servidor web.
if (args is [ComandoCriarAdministrador.Nome, ..])
{
    return await ComandoCriarAdministrador.ExecutarAsync(
        app.Services, Console.In, Console.Out, entradaInterativa: !Console.IsInputRedirected, CancellationToken.None);
}

app.UsarCabecalhosDeSeguranca();

// Erros inesperados: resposta padrão (ProblemDetails), sem detalhes internos. Pedido malformado (ex.: JSON
// inválido) continua 400: em Desenvolvimento o ASP.NET o lança como BadHttpRequestException.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = erro => erro is BadHttpRequestException pedidoInvalido
        ? pedidoInvalido.StatusCode
        : StatusCodes.Status500InternalServerError,
});
app.UseHttpsRedirection();
app.UsarArquivosDoPainel();
app.UsarVerificacaoDeOrigem();
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<ValidacaoAntiCsrf>();

// Verificação de que o servidor e o banco estão no ar (usada pelos testes e pela implantação).
app.MapGet("/saude", async (CentralTIDbContext banco, CancellationToken cancelamento) =>
    await banco.Database.CanConnectAsync(cancelamento)
        ? Results.Ok(new { status = "ok", banco = "ok" })
        : Results.Json(new { status = "indisponivel", banco = "falha" }, statusCode: StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

app.MapearAutenticacao();
app.MapearUsuarios();
app.MapearDemandas();
app.MapearConfiguracao();
app.MapearTempoReal();
app.MapearPainel();

await app.RunAsync();
return 0;

static string ObterConexao(IConfiguration configuracao)
{
    var conexao = configuracao.GetConnectionString("CentralTI");
    return string.IsNullOrWhiteSpace(conexao)
        ? throw new InvalidOperationException(
            "A conexão 'CentralTI' não está configurada. Em desenvolvimento, execute deploy/dev/configurar-banco-dev.ps1 " +
            "(user-secrets); no servidor, defina a variável de ambiente ConnectionStrings__CentralTI.")
        : conexao;
}
