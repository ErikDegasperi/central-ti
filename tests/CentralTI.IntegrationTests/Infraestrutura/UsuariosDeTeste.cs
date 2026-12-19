using CentralTI.Domain.Entidades;
using CentralTI.Infrastructure.Persistence;
using CentralTI.Infrastructure.Seguranca;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Cria usuários direto no banco, todos com a mesma <see cref="Senha"/>. O hash é calculado uma vez por
/// execução: o PBKDF2 é lento de propósito.
/// </summary>
public static class UsuariosDeTeste
{
    public const string Senha = "senha-de-teste-123";

    private static readonly Lazy<string> HashDaSenha = new(() => new HashDeSenhaPbkdf2().Gerar(Senha));

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    /// <summary>Login único por chamada (o banco é compartilhado pelos testes).</summary>
    public static string NovoLogin(string prefixo) => $"{prefixo}_{Guid.NewGuid():N}"[..Math.Min(60, prefixo.Length + 13)];

    public static CentralTIDbContext Contexto(string conexao) =>
        new(new DbContextOptionsBuilder<CentralTIDbContext>().UseNpgsql(conexao).Options);

    public static async Task<Usuario> CriarAsync(
        string conexao, PerfilUsuario perfil, bool atendeDemandas = false, bool ativo = true, string? login = null, string? nome = null)
    {
        await using var contexto = Contexto(conexao);
        var usuario = new Usuario
        {
            Nome = nome ?? $"Usuário {perfil}",
            Login = login ?? NovoLogin(perfil.ToString().ToLowerInvariant()),
            SenhaHash = HashDaSenha.Value,
            Perfil = perfil,
            AtendeDemandas = atendeDemandas,
            Ativo = ativo,
            CriadoEm = DateTimeOffset.UtcNow,
        };
        contexto.Add(usuario);
        await contexto.SaveChangesAsync(Cancelamento);
        return usuario;
    }

    /// <summary>Executa SQL de contagem pelo Npgsql (parâmetros posicionais $1, $2...).</summary>
    public static async Task<long> ContarAsync(string conexao, string sql, params object[] parametros)
    {
        await using var conexaoBanco = new NpgsqlConnection(conexao);
        await conexaoBanco.OpenAsync(Cancelamento);
        await using var comando = new NpgsqlCommand(sql, conexaoBanco);
        foreach (var parametro in parametros)
        {
            comando.Parameters.Add(new NpgsqlParameter { Value = parametro });
        }

        return (long)(await comando.ExecuteScalarAsync(Cancelamento))!;
    }

    /// <summary>Executa SQL de alteração pelo Npgsql (parâmetros posicionais $1, $2...).</summary>
    public static async Task ExecutarAsync(string conexao, string sql, params object[] parametros)
    {
        await using var conexaoBanco = new NpgsqlConnection(conexao);
        await conexaoBanco.OpenAsync(Cancelamento);
        await using var comando = new NpgsqlCommand(sql, conexaoBanco);
        foreach (var parametro in parametros)
        {
            comando.Parameters.Add(new NpgsqlParameter { Value = parametro });
        }

        await comando.ExecuteNonQueryAsync(Cancelamento);
    }
}
