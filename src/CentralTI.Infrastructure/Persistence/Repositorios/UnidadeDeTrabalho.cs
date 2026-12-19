using CentralTI.Application.Portas;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

internal sealed class UnidadeDeTrabalho(CentralTIDbContext banco) : IUnidadeDeTrabalho
{
    /// <summary>Restrições de unicidade do banco que os casos de uso sabem tratar.</summary>
    private static readonly Dictionary<string, Unicidade> Unicidades = new(StringComparer.Ordinal)
    {
        ["ux_usuarios_login_minusculo"] = Unicidade.LoginDoUsuario,
        ["IX_historico_eventos_chave_idempotencia"] = Unicidade.ChaveDeIdempotencia,
    };

    public async Task SalvarAsync(CancellationToken cancelamento)
    {
        try
        {
            await banco.SaveChangesAsync(cancelamento);
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: { } restricao,
        } && Unicidades.TryGetValue(restricao, out var unicidade))
        {
            throw new ConflitoDeUnicidadeException(unicidade, erro);
        }
    }

    public async Task<T> ExecutarEmTransacaoAsync<T>(Func<Task<T>> operacao, CancellationToken cancelamento)
    {
        // Sem Commit (exceção na operação), o descarte da transação desfaz tudo.
        await using var transacao = await banco.Database.BeginTransactionAsync(cancelamento);
        var resultado = await operacao();
        await transacao.CommitAsync(cancelamento);
        return resultado;
    }
}
