using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Autenticacao;

public abstract record ResultadoDoLogin
{
    public sealed record Sucesso(Usuario Usuario) : ResultadoDoLogin;

    /// <summary>Pedido malformado (campo vazio ou longo demais). Não conta como tentativa: nada é registrado.</summary>
    public sealed record Invalido(IReadOnlyDictionary<string, string[]> Erros) : ResultadoDoLogin;

    /// <summary>
    /// Login inexistente, senha incorreta ou usuário inativo. A resposta é a mesma nos três casos,
    /// para não revelar quais logins existem; o motivo fica só no histórico.
    /// </summary>
    public sealed record Recusado : ResultadoDoLogin;
}
