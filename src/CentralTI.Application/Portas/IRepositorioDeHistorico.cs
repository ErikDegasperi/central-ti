using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

/// <summary>Histórico somente acréscimo: não há como alterar nem apagar eventos.</summary>
public interface IRepositorioDeHistorico
{
    /// <summary>Acrescenta o evento; ele é gravado em <see cref="IUnidadeDeTrabalho.SalvarAsync"/>, junto com a ação.</summary>
    void Adicionar(HistoricoEvento evento);

    /// <summary>O evento gravado com esta chave de idempotência, se houver (RN-14).</summary>
    Task<HistoricoEvento?> ObterPorChaveAsync(string chaveIdempotencia, CancellationToken cancelamento);
}
