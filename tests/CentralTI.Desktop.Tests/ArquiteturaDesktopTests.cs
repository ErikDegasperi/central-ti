using System.Reflection;

namespace CentralTI.Desktop.Tests;

public class ArquiteturaDesktopTests
{
    private static readonly string[] Proibidos =
    [
        "CentralTI.Domain",
        "CentralTI.Application",
        "CentralTI.Infrastructure",
        "CentralTI.Api",
        "Microsoft.EntityFrameworkCore",
        "Npgsql",
    ];

    [Fact]
    public void Aplicativo_windows_depende_so_dos_contratos()
    {
        var referencias = Assembly.Load("CentralTI.Desktop")
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .ToList();

        Assert.DoesNotContain(referencias, r => Proibidos.Any(p => r.StartsWith(p, StringComparison.Ordinal)));
    }
}
