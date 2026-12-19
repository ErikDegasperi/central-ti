using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

internal sealed class RepositorioDeUsuarios(CentralTIDbContext banco) : IRepositorioDeUsuarios
{
    // FindAsync reaproveita o usuário já carregado na mesma requisição (ex.: pela validação da sessão).
    public Task<Usuario?> ObterPorIdAsync(int id, CancellationToken cancelamento) =>
        banco.Set<Usuario>().FindAsync([id], cancelamento).AsTask();

    // lower(login) = @login: usa o índice único ux_usuarios_login_minusculo.
    public Task<Usuario?> ObterPorLoginAsync(string login, CancellationToken cancelamento)
    {
        var minusculo = login.ToLowerInvariant();
        return banco.Set<Usuario>().SingleOrDefaultAsync(u => u.Login.ToLower() == minusculo, cancelamento);
    }

    public async Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken cancelamento) =>
        await banco.Set<Usuario>().AsNoTracking().OrderBy(u => u.Nome).ThenBy(u => u.Id).ToListAsync(cancelamento);

    public void Adicionar(Usuario usuario) => banco.Add(usuario);
}
