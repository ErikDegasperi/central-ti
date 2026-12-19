using System.Reflection;

namespace CentralTI.Application.Tests;

public class ArquiteturaAplicacaoTests
{
    private static readonly string[] Proibidos =
    [
        "CentralTI.Infrastructure",
        "CentralTI.Api",
        "CentralTI.Contracts",
        "CentralTI.Desktop",
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "PresentationFramework",
    ];

    [Fact]
    public void Aplicacao_nao_depende_de_infraestrutura_api_nem_interface()
    {
        var referencias = Assembly.Load("CentralTI.Application")
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToList();

        Assert.DoesNotContain(referencias, r => Proibidos.Any(p => r.StartsWith(p, StringComparison.Ordinal)));
    }
}
