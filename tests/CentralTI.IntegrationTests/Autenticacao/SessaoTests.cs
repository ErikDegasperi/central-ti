using System.Net;
using System.Net.Http.Json;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Domain.Entidades;
using CentralTI.Infrastructure.Seguranca;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>A sessão é conferida no banco a cada requisição: o cookie não guarda autorização vencida.</summary>
public sealed class SessaoTests(BancoDeTestes banco) : IAsyncLifetime
{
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
    public async Task Usuario_desativado_perde_a_sessao_aberta_na_hora()
    {
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(tecnico.Login);

        await AlterarAsync(tecnico.Id, u => u.SetProperty(x => x.Ativo, false));

        using var sessao = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
    }

    [Fact]
    public async Task Mudanca_de_atende_demandas_e_de_perfil_vale_na_requisicao_seguinte()
    {
        var administrador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Administrador);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(administrador.Login);
        Assert.False((await SessaoAsync(cliente)).Permissoes.Atender);

        await AlterarAsync(administrador.Id, u => u.SetProperty(x => x.AtendeDemandas, true));
        var atendendo = await SessaoAsync(cliente);
        Assert.True(atendendo.AtendeDemandas);
        Assert.True(atendendo.Permissoes.Atender);

        await AlterarAsync(administrador.Id, u => u
            .SetProperty(x => x.AtendeDemandas, false)
            .SetProperty(x => x.Perfil, PerfilUsuario.Recepcao));
        var recepcao = await SessaoAsync(cliente);
        Assert.Equal("Recepcao", recepcao.Perfil);
        Assert.Equal(new PermissoesDto(CriarDemanda: true, Atender: false, DevolverOuCancelar: true, Administrar: false, Editar: true),
            recepcao.Permissoes);
    }

    [Fact]
    public async Task Troca_de_senha_encerra_as_sessoes_abertas()
    {
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        using var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(recepcao.Login);

        var novoHash = new HashDeSenhaPbkdf2().Gerar("outra-senha-456");
        await AlterarAsync(recepcao.Id, u => u.SetProperty(x => x.SenhaHash, novoHash));

        using var sessao = await cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
    }

    private async Task AlterarAsync(int usuarioId, Action<Microsoft.EntityFrameworkCore.Query.UpdateSettersBuilder<Usuario>> alteracao)
    {
        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        await contexto.Set<Usuario>().Where(u => u.Id == usuarioId).ExecuteUpdateAsync(alteracao, Cancelamento);
    }

    private static async Task<SessaoDto> SessaoAsync(ClienteDaApi cliente)
    {
        using var resposta = await cliente.ObterSessaoAsync();
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<SessaoDto>(Cancelamento))!;
    }
}
