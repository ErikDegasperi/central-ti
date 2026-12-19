using System.Reflection;

namespace CentralTI.Domain.Tests;

public class ArquiteturaDominioTests
{
    private static readonly string[] Proibidos =
    [
        "CentralTI.",
        "Microsoft.AspNetCore",
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
        "PresentationFramework",
        "PresentationCore",
        "WindowsBase",
    ];

    [Fact]
    public void Dominio_nao_depende_de_outras_camadas_nem_de_frameworks()
    {
        var referencias = Assembly.Load("CentralTI.Domain")
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToList();

        Assert.DoesNotContain(referencias, r => Proibidos.Any(p => r.StartsWith(p, StringComparison.Ordinal)));
    }
}
