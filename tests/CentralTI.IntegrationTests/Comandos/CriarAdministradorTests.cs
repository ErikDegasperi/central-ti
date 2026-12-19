using CentralTI.Api.Comandos;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.IntegrationTests.Comandos;

/// <summary>Comando "criar-administrador", com a entrada redirecionada (uma linha por campo).</summary>
public sealed class CriarAdministradorTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string Senha = "senha-do-admin-1";

    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Cria_administrador_ativo_com_hash_registra_o_evento_e_ele_consegue_entrar()
    {
        var login = UsuariosDeTeste.NovoLogin("admin");

        var (codigo, saida) = await ExecutarAsync("  Administrador Geral  ", login, Senha, Senha);

        Assert.Equal(0, codigo);
        Assert.Contains($"Administrador \"{login}\" criado", saida, StringComparison.Ordinal);
        Assert.DoesNotContain(Senha, saida, StringComparison.Ordinal);

        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        var usuario = await contexto.Set<Usuario>().SingleAsync(u => u.Login == login, Cancelamento);
        Assert.Equal("Administrador Geral", usuario.Nome);
        Assert.Equal(PerfilUsuario.Administrador, usuario.Perfil);
        Assert.True(usuario.Ativo);
        Assert.False(usuario.AtendeDemandas);
        Assert.StartsWith("pbkdf2-sha256$600000$", usuario.SenhaHash, StringComparison.Ordinal);
        Assert.DoesNotContain(Senha, usuario.SenhaHash, StringComparison.Ordinal);

        Assert.Equal(1, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where tipo = 'USUARIO_CRIADO' and usuario_id is null " +
            "and usuario_nome = 'Sistema' and dados->>'login' = $1 and dados->>'perfil' = 'Administrador' " +
            "and strpos(dados::text, $2) = 0", login, Senha));

        using var cliente = ClienteDaApi.Criar(_fabrica);
        using var resposta = await cliente.EntrarAsync(login, Senha);
        resposta.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Descarta_o_BOM_que_o_PowerShell_manda_no_inicio_da_entrada()
    {
        var login = UsuariosDeTeste.NovoLogin("bom");

        var (codigo, _) = await ExecutarAsync("﻿Administrador", login, Senha, Senha);

        Assert.Equal(0, codigo);
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        Assert.Equal("Administrador", (await contexto.Set<Usuario>().SingleAsync(u => u.Login == login, Cancelamento)).Nome);
    }

    [Fact]
    public async Task Recusa_login_repetido_sem_diferenciar_maiusculas_e_nao_grava_nada()
    {
        var existente = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);

        var (codigo, saida) = await ExecutarAsync("Outro", existente.Login.ToUpperInvariant(), Senha, Senha);

        Assert.Equal(1, codigo);
        Assert.Contains("Já existe um usuário com este login.", saida, StringComparison.Ordinal);
        Assert.Equal(1, await ContarUsuariosAsync(existente.Login));
    }

    [Theory]
    [InlineData("A", "senha-boa-123", "senha-boa-123", "O nome deve ter entre 2 e 120 caracteres.")]
    [InlineData("Nome Válido", "curt", "curt", "A senha deve ter no mínimo 5 caracteres.")]
    [InlineData("Nome Válido", "senha-boa-123", "senha-boa-124", "As senhas não conferem. Nada foi gravado.")]
    public async Task Recusa_dados_invalidos_e_nao_grava_nada(string nome, string senha, string confirmacao, string mensagem)
    {
        var login = UsuariosDeTeste.NovoLogin("invalido");

        var (codigo, saida) = await ExecutarAsync(nome, login, senha, confirmacao);

        Assert.Equal(1, codigo);
        Assert.Contains(mensagem, saida, StringComparison.Ordinal);
        Assert.Equal(0, await ContarUsuariosAsync(login));
    }

    private async Task<(int Codigo, string Saida)> ExecutarAsync(string nome, string login, string senha, string confirmacao)
    {
        using var entrada = new StringReader($"{nome}\n{login}\n{senha}\n{confirmacao}\n");
        await using var saida = new StringWriter();
        var codigo = await ComandoCriarAdministrador.ExecutarAsync(
            _fabrica.Services, entrada, saida, entradaInterativa: false, Cancelamento);
        return (codigo, saida.ToString());
    }

    private Task<long> ContarUsuariosAsync(string login) =>
        UsuariosDeTeste.ContarAsync(_conexao, "select count(*) from usuarios where lower(login) = lower($1)", login);
}
