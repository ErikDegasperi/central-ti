using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace CentralTI.Api.Autenticacao;

/// <summary>
/// As chaves que cifram os cookies de sessão e anti-CSRF (Etapa 13). Com <c>ProtecaoDeDados:Pasta</c>, elas ficam
/// nessa pasta, cifradas pela DPAPI da conta do serviço: reiniciar o serviço ou o servidor não derruba as sessões
/// (REC-05). Sem a pasta (desenvolvimento e testes), valem as chaves padrão do usuário do Windows. Em produção, a
/// pasta é obrigatória: o servidor não sobe sem ela.
/// </summary>
public static class ProtecaoDeDados
{
    public const string ChaveDaPasta = "ProtecaoDeDados:Pasta";

    /// <summary>O nome da aplicação nas chaves: muda de pasta de instalação sem perder as sessões.</summary>
    public const string NomeDaAplicacao = "CentralTI";

    /// <summary>
    /// A pasta é lida quando as opções são montadas (e não aqui), para valer também a configuração acrescentada
    /// depois do registro dos serviços (a dos testes).
    /// </summary>
    public static IServiceCollection AdicionarProtecaoDeDados(this IServiceCollection services)
    {
        services.AddDataProtection();
        services.AddOptions<DataProtectionOptions>().Configure<IConfiguration>((opcoes, configuracao) =>
        {
            if (Pasta(configuracao) is not null)
            {
                opcoes.ApplicationDiscriminator = NomeDaAplicacao;
            }
        });
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, ILoggerFactory>((opcoes, configuracao, registro) =>
        {
            if (Pasta(configuracao) is not { } pasta)
            {
                return;
            }

            opcoes.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(pasta), registro);
            if (OperatingSystem.IsWindows())
            {
                opcoes.XmlEncryptor = new DpapiXmlEncryptor(protectToLocalMachine: false, registro);
            }
        });

        return services;
    }

    /// <summary>Falha rápida em produção sem a pasta das chaves (a mensagem diz o que configurar).</summary>
    public static void ExigirEmProducao(IHostEnvironment ambiente, IConfiguration configuracao)
    {
        if (ambiente.IsProduction() && Pasta(configuracao) is null)
        {
            throw new InvalidOperationException(
                $"Em produção, configure '{ChaveDaPasta}' (a pasta das chaves das sessões; o instalador do servidor grava " +
                "em appsettings.Production.json). Sem ela, cada reinício do serviço derrubaria todas as sessões.");
        }
    }

    private static string? Pasta(IConfiguration configuracao) =>
        string.IsNullOrWhiteSpace(configuracao[ChaveDaPasta]) ? null : configuracao[ChaveDaPasta];
}
