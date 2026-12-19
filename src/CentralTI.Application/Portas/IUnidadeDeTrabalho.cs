namespace CentralTI.Application.Portas;

/// <summary>Gravação no banco. Cada <see cref="SalvarAsync"/> é uma transação, salvo dentro de <see cref="ExecutarEmTransacaoAsync{T}"/>.</summary>
public interface IUnidadeDeTrabalho
{
    /// <summary>
    /// Grava tudo o que foi acrescentado ou alterado pelos repositórios. Se o banco recusar por uma
    /// <see cref="Unicidade"/> conhecida, lança <see cref="ConflitoDeUnicidadeException"/>.
    /// </summary>
    Task SalvarAsync(CancellationToken cancelamento);

    /// <summary>
    /// Executa a operação numa transação: tudo o que ela gravar vale junto, ou nada vale (RN-12).
    /// Usado quando o evento do histórico precisa do identificador gerado pela primeira gravação.
    /// </summary>
    Task<T> ExecutarEmTransacaoAsync<T>(Func<Task<T>> operacao, CancellationToken cancelamento);
}
