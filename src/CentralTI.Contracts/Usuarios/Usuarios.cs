namespace CentralTI.Contracts.Usuarios;

/// <summary>Gestão de usuários: só o administrador.</summary>
public static class RotasDeUsuarios
{
    public const string Base = "/api/usuarios";

    public static string Usuario(int id) => $"{Base}/{id}";

    public static string Senha(int id) => $"{Base}/{id}/senha";

    public static string Desativar(int id) => $"{Base}/{id}/desativar";

    public static string Reativar(int id) => $"{Base}/{id}/reativar";
}

/// <summary><see cref="Perfil"/>: "Recepcao", "Tecnico" ou "Administrador". A senha nunca sai do servidor.</summary>
public sealed record UsuarioDto(int Id, string Nome, string Login, string Perfil, bool AtendeDemandas, bool Ativo, DateTimeOffset CriadoEm);

public sealed record PedidoDeNovoUsuario(string? Nome, string? Login, string? Senha, string? Perfil, bool AtendeDemandas);

/// <summary>Dados cadastrais. A senha (PUT .../senha) e a situação (desativar/reativar) têm rotas próprias.</summary>
public sealed record PedidoDeAlteracaoDeUsuario(string? Nome, string? Login, string? Perfil, bool AtendeDemandas);

public sealed record PedidoDeNovaSenha(string? Senha);
