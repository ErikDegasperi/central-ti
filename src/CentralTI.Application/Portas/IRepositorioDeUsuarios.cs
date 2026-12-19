using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

public interface IRepositorioDeUsuarios
{
    Task<Usuario?> ObterPorIdAsync(int id, CancellationToken cancelamento);

    /// <summary>Busca pelo login sem diferenciar maiúsculas de minúsculas.</summary>
    Task<Usuario?> ObterPorLoginAsync(string login, CancellationToken cancelamento);

    /// <summary>Todos os usuários, ativos e inativos, por nome.</summary>
    Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken cancelamento);

    /// <summary>Acrescenta o usuário; ele é gravado em <see cref="IUnidadeDeTrabalho.SalvarAsync"/>.</summary>
    void Adicionar(Usuario usuario);
}
