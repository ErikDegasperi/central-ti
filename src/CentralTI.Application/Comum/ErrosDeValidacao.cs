namespace CentralTI.Application.Comum;

/// <summary>Erros de validação por campo (RN-05). O nome do campo é o do pedido (ex.: "login").</summary>
public sealed class ErrosDeValidacao
{
    private readonly Dictionary<string, List<string>> _erros = [];

    public bool Vazio => _erros.Count == 0;

    public void Adicionar(string campo, string mensagem)
    {
        if (!_erros.TryGetValue(campo, out var mensagens))
        {
            mensagens = [];
            _erros[campo] = mensagens;
        }

        mensagens.Add(mensagem);
    }

    public IReadOnlyDictionary<string, string[]> PorCampo() =>
        _erros.ToDictionary(par => par.Key, par => par.Value.ToArray());
}
