namespace CentralTI.Application.Comum;

/// <summary>Resultado de um caso de uso: o valor, ou o motivo esperado da recusa (sem exceção).</summary>
public abstract record Resultado<T>
{
    public sealed record Sucesso(T Valor) : Resultado<T>;

    /// <summary>Entrada inválida: erro por campo (RN-05). Nada foi gravado.</summary>
    public sealed record Invalido(IReadOnlyDictionary<string, string[]> Erros) : Resultado<T>;

    public sealed record NaoEncontrado(string Mensagem) : Resultado<T>;

    /// <summary>A operação não vale no estado atual (ex.: desativar o próprio usuário). Nada foi gravado.</summary>
    public sealed record Conflito(string Mensagem) : Resultado<T>;

    /// <summary>O usuário não pode fazer esta ação neste recurso (ex.: concluir a demanda de outro técnico). Nada foi gravado.</summary>
    public sealed record Proibido(string Mensagem) : Resultado<T>;
}
