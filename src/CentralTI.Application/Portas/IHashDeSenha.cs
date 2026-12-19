namespace CentralTI.Application.Portas;

/// <summary>Gera e confere hashes de senha. A senha nunca é guardada nem registrada.</summary>
public interface IHashDeSenha
{
    string Gerar(string senha);

    /// <summary>Confere a senha com o hash. Hash vazio ou malformado: falso (nunca lança exceção).</summary>
    bool Verificar(string senha, string hash);

    /// <summary>
    /// Hash válido de um valor aleatório, que nenhuma senha confere. Conferi-lo custa o mesmo que conferir um hash
    /// real: é usado quando o login não existe, para o tempo de resposta não revelar quais logins existem.
    /// </summary>
    string HashFicticio { get; }
}
