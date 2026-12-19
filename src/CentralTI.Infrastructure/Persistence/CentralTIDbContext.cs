using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence;

/// <summary>
/// Contexto do EF Core sobre o PostgreSQL. Mapeamentos em <c>Mapeamento\</c>, aplicados automaticamente.
/// Colunas em snake_case (ex.: empresa), tabelas em português e no plural.
/// </summary>
public sealed partial class CentralTIDbContext(DbContextOptions<CentralTIDbContext> opcoes) : DbContext(opcoes)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CentralTIDbContext).Assembly);

        foreach (var entidade in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var propriedade in entidade.GetProperties())
            {
                propriedade.SetColumnName(ParaSnakeCase(propriedade.Name));
            }
        }
    }

    private static string ParaSnakeCase(string nome) =>
        LimiteDePalavra().Replace(nome, "_").ToLowerInvariant();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])")]
    private static partial Regex LimiteDePalavra();
}
