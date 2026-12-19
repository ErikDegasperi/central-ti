namespace CentralTI.Domain.Entidades;

public class Usuario
{
    // Limites do cadastro (especificação §3.2). O banco garante os mesmos limites.
    public const int TamanhoMinimoNome = 2;
    public const int TamanhoMaximoNome = 120;
    public const int TamanhoMaximoLogin = 60;
    public const int TamanhoMinimoSenha = 5;

    /// <summary>Limite técnico, só para recusar entradas absurdas.</summary>
    public const int TamanhoMaximoSenha = 256;

    public int Id { get; set; }

    public required string Nome { get; set; }

    /// <summary>Login único, sem diferenciar maiúsculas de minúsculas.</summary>
    public required string Login { get; set; }

    /// <summary>Hash seguro da senha (nunca a senha).</summary>
    public required string SenhaHash { get; set; }

    public PerfilUsuario Perfil { get; set; }

    /// <summary>"Atende demandas: Sim/Não". Só faz sentido para o Administrador.</summary>
    public bool AtendeDemandas { get; set; }

    public bool Ativo { get; set; } = true;

    public DateTimeOffset CriadoEm { get; set; }
}
