using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.Usuarios;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace CentralTI.IntegrationTests.Usuarios;

/// <summary>Gestão de usuários pelo administrador, pela API real, com PostgreSQL real.</summary>
public sealed class UsuariosTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string SenhaNova = "senha-nova-789";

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
    public async Task Lista_traz_ativos_e_inativos_sem_expor_a_senha()
    {
        using var admin = await EntrarComoAdministradorAsync();
        var ativo = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var inativo = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao, ativo: false);

        using var resposta = await admin.Cliente.GetAsync(RotasDeUsuarios.Base);
        var texto = await resposta.Content.ReadAsStringAsync(Cancelamento);
        var lista = JsonSerializer.Deserialize<List<UsuarioDto>>(texto, JsonSerializerOptions.Web)!;
        using var json = JsonDocument.Parse(texto);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Contains(lista, u => u.Id == ativo.Id && u.Ativo && u.Perfil == "Tecnico");
        Assert.Contains(lista, u => u.Id == inativo.Id && !u.Ativo && u.Perfil == "Recepcao");
        Assert.All(json.RootElement.EnumerateArray(), item => Assert.Equal(
            ["atendeDemandas", "ativo", "criadoEm", "id", "login", "nome", "perfil"],
            item.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)));
        Assert.DoesNotContain("pbkdf2", texto, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("Recepcao", false)]
    [InlineData("Tecnico", false)]
    [InlineData("Administrador", false)]
    [InlineData("Administrador", true)]
    public async Task Administrador_cria_usuario_que_consegue_entrar_e_o_evento_registra_quem_criou(string perfil, bool atendeDemandas)
    {
        using var admin = await EntrarComoAdministradorAsync();
        var login = UsuariosDeTeste.NovoLogin("novo");

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("  Fulano de Tal  ", $" {login} ", SenhaNova, perfil, atendeDemandas));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = await ClienteDaApi.LerAsync<UsuarioDto>(resposta);
        Assert.Equal(RotasDeUsuarios.Usuario(criado.Id), resposta.Headers.Location?.OriginalString);
        Assert.Equal(("Fulano de Tal", login, perfil, atendeDemandas, true),
            (criado.Nome, criado.Login, criado.Perfil, criado.AtendeDemandas, criado.Ativo));

        using var novo = ClienteDaApi.Criar(_fabrica);
        using var entrada = await novo.EntrarAsync(login, SenhaNova);
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);

        var evento = Assert.Single(await EventosDoUsuarioAsync(criado.Id));
        Assert.Equal("USUARIO_CRIADO", evento.Tipo);
        Assert.Equal((admin.Usuario.Id, admin.Usuario.Nome, "Administrador"), (evento.AutorId, evento.AutorNome, evento.AutorPerfil));
        Assert.Equal(login, evento.Dados.GetProperty("login").GetString());
        Assert.Equal(perfil, evento.Dados.GetProperty("perfil").GetString());
        Assert.DoesNotContain(SenhaNova, evento.DadosTexto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Cadastro_invalido_devolve_todos_os_erros_por_campo_e_nao_grava_nada()
    {
        using var admin = await EntrarComoAdministradorAsync();

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("A", "", "curt", "Gerente", AtendeDemandas: false));

        var erros = await ErrosAsync(resposta);
        Assert.Equal(["login", "nome", "perfil", "senha"], erros.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("O nome deve ter entre 2 e 120 caracteres.", Assert.Single(erros["nome"]));
        Assert.Equal("Informe o login.", Assert.Single(erros["login"]));
        Assert.Equal("A senha deve ter no mínimo 5 caracteres.", Assert.Single(erros["senha"]));
        Assert.Equal("Informe o perfil: Recepcao, Tecnico ou Administrador.", Assert.Single(erros["perfil"]));
        Assert.Equal(0, await ContarEventosDeAsync(admin.Usuario.Id));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("tecnico")]
    [InlineData("1")]
    [InlineData("Gerente")]
    public async Task So_aceita_o_nome_exato_do_perfil(string? perfil)
    {
        using var admin = await EntrarComoAdministradorAsync();
        var login = UsuariosDeTeste.NovoLogin("perfil");

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("Fulano", login, SenhaNova, perfil, AtendeDemandas: false));

        Assert.Equal(["perfil"], (await ErrosAsync(resposta)).Keys);
        Assert.Equal(0, await ContarUsuariosAsync(login));
    }

    [Theory]
    [InlineData("Recepcao")]
    [InlineData("Tecnico")]
    public async Task So_o_administrador_pode_ter_atende_demandas(string perfil)
    {
        using var admin = await EntrarComoAdministradorAsync();

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("Fulano", UsuariosDeTeste.NovoLogin("atende"), SenhaNova, perfil, AtendeDemandas: true));

        var erros = await ErrosAsync(resposta);
        Assert.Equal("Só o administrador pode ter \"Atende demandas\".", Assert.Single(Assert.Single(erros).Value));
    }

    [Fact]
    public async Task Login_repetido_e_recusado_sem_diferenciar_maiusculas()
    {
        using var admin = await EntrarComoAdministradorAsync();
        var existente = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("Outro", existente.Login.ToUpperInvariant(), SenhaNova, "Recepcao", AtendeDemandas: false));

        Assert.Equal("Já existe um usuário com este login.", Assert.Single((await ErrosAsync(resposta))["login"]));
        Assert.Equal(1, await ContarUsuariosAsync(existente.Login));
    }

    [Fact]
    public async Task Cadastros_simultaneos_com_o_mesmo_login_criam_um_so_e_os_outros_recebem_erro_no_campo()
    {
        // Passam juntos pela conferência prévia; o índice único do banco decide, e a recusa vira erro no campo, nunca 500.
        using var admin = await EntrarComoAdministradorAsync();
        var login = UsuariosDeTeste.NovoLogin("corrida");
        var tokens = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => admin.Cliente.ObterTokenCsrfAsync()));

        var respostas = await Task.WhenAll(tokens.Select(token => admin.Cliente.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("Corrida", login, SenhaNova, "Tecnico", AtendeDemandas: false), token)));

        try
        {
            Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Equal(9, respostas.Count(r => r.StatusCode == HttpStatusCode.BadRequest));
            foreach (var recusa in respostas.Where(r => r.StatusCode == HttpStatusCode.BadRequest))
            {
                Assert.Equal("Já existe um usuário com este login.", Assert.Single((await ErrosAsync(recusa))["login"]));
            }

            Assert.Equal(1, await ContarUsuariosAsync(login));
            Assert.Equal(1, await UsuariosDeTeste.ContarAsync(_conexao,
                "select count(*) from historico_eventos where tipo = 'USUARIO_CRIADO' and dados->>'login' = $1", login));
        }
        finally
        {
            foreach (var resposta in respostas)
            {
                resposta.Dispose();
            }
        }
    }

    [Fact]
    public async Task Alteracao_registra_antes_e_depois_e_vale_na_sessao_aberta_do_usuario()
    {
        using var admin = await EntrarComoAdministradorAsync();
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        using (var antes = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Base, NovaDemanda()))
        {
            Assert.Equal(HttpStatusCode.Forbidden, antes.StatusCode);
        }

        using var resposta = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(tecnico.Usuario.Id),
            new PedidoDeAlteracaoDeUsuario("Nome Novo", tecnico.Usuario.Login, "Recepcao", AtendeDemandas: false));

        var alterado = await ClienteDaApi.LerAsync<UsuarioDto>(resposta);
        Assert.Equal(("Nome Novo", "Recepcao"), (alterado.Nome, alterado.Perfil));
        using (var depois = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Base, NovaDemanda()))
        {
            Assert.Equal(HttpStatusCode.Created, depois.StatusCode);
        }

        var evento = Assert.Single(await EventosDoUsuarioAsync(tecnico.Usuario.Id));
        Assert.Equal("USUARIO_ALTERADO", evento.Tipo);
        Assert.Equal(admin.Usuario.Id, evento.AutorId);
        var alteracoes = evento.Dados.GetProperty("alteracoes");
        Assert.Equal(["nome", "perfil"], alteracoes.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal((tecnico.Usuario.Nome, "Nome Novo"),
            (alteracoes.GetProperty("nome").GetProperty("de").GetString(), alteracoes.GetProperty("nome").GetProperty("para").GetString()));
        Assert.Equal(("Tecnico", "Recepcao"),
            (alteracoes.GetProperty("perfil").GetProperty("de").GetString(), alteracoes.GetProperty("perfil").GetProperty("para").GetString()));
    }

    [Fact]
    public async Task Alteracao_sem_mudanca_nao_grava_evento()
    {
        using var admin = await EntrarComoAdministradorAsync();
        var usuario = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);

        using var resposta = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(usuario.Id),
            new PedidoDeAlteracaoDeUsuario($" {usuario.Nome} ", usuario.Login, "Tecnico", AtendeDemandas: false));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Empty(await EventosDoUsuarioAsync(usuario.Id));
    }

    [Fact]
    public async Task Login_de_outro_usuario_e_recusado_mas_mudar_so_as_maiusculas_do_proprio_e_aceito()
    {
        using var admin = await EntrarComoAdministradorAsync();
        var usuario = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var outro = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);

        using var deOutro = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(usuario.Id),
            new PedidoDeAlteracaoDeUsuario(usuario.Nome, outro.Login, "Tecnico", AtendeDemandas: false));
        using var maiusculas = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(usuario.Id),
            new PedidoDeAlteracaoDeUsuario(usuario.Nome, usuario.Login.ToUpperInvariant(), "Tecnico", AtendeDemandas: false));

        Assert.Equal("Já existe um usuário com este login.", Assert.Single((await ErrosAsync(deOutro))["login"]));
        Assert.Equal(usuario.Login.ToUpperInvariant(), (await ClienteDaApi.LerAsync<UsuarioDto>(maiusculas)).Login);
    }

    [Fact]
    public async Task Segundo_perfil_para_o_mesmo_usuario_e_recusado()
    {
        // CA-01, SEG-05: o perfil é um valor só; uma lista não é aceita.
        using var admin = await EntrarComoAdministradorAsync();
        var usuario = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);

        using var resposta = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(usuario.Id),
            new { nome = usuario.Nome, login = usuario.Login, perfil = new[] { "Tecnico", "Recepcao" }, atendeDemandas = false });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        using var consulta = await admin.Cliente.GetAsync(RotasDeUsuarios.Usuario(usuario.Id));
        Assert.Equal("Tecnico", (await ClienteDaApi.LerAsync<UsuarioDto>(consulta)).Perfil);
        Assert.Empty(await EventosDoUsuarioAsync(usuario.Id));
    }

    [Fact]
    public async Task Administrador_nao_muda_o_proprio_perfil_mas_muda_o_proprio_atende_demandas()
    {
        using var admin = await EntrarComoAdministradorAsync();
        var eu = admin.Usuario;

        using var perfil = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(eu.Id),
            new PedidoDeAlteracaoDeUsuario(eu.Nome, eu.Login, "Tecnico", AtendeDemandas: false));
        using var atende = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(eu.Id),
            new PedidoDeAlteracaoDeUsuario(eu.Nome, eu.Login, "Administrador", AtendeDemandas: true));

        Assert.Equal("Você não pode mudar o próprio perfil.", Assert.Single((await ErrosAsync(perfil))["perfil"]));
        Assert.True((await ClienteDaApi.LerAsync<UsuarioDto>(atende)).AtendeDemandas);
    }

    [Fact]
    public async Task Redefinir_senha_troca_a_senha_encerra_as_sessoes_do_usuario_e_nao_registra_a_senha()
    {
        using var admin = await EntrarComoAdministradorAsync();
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);

        using var curta = await admin.Cliente.PutAsync(RotasDeUsuarios.Senha(tecnico.Usuario.Id), new PedidoDeNovaSenha("curt"));
        using var resposta = await admin.Cliente.PutAsync(RotasDeUsuarios.Senha(tecnico.Usuario.Id), new PedidoDeNovaSenha(SenhaNova));

        Assert.Equal("A senha deve ter no mínimo 5 caracteres.", Assert.Single((await ErrosAsync(curta))["senha"]));
        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        using (var sessao = await tecnico.Cliente.ObterSessaoAsync())
        {
            Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
        }

        using var outro = ClienteDaApi.Criar(_fabrica);
        using (var antiga = await outro.EntrarAsync(tecnico.Usuario.Login, UsuariosDeTeste.Senha))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, antiga.StatusCode);
        }

        using (var nova = await outro.EntrarAsync(tecnico.Usuario.Login, SenhaNova))
        {
            Assert.Equal(HttpStatusCode.OK, nova.StatusCode);
        }

        var evento = Assert.Single(await EventosDoUsuarioAsync(tecnico.Usuario.Id), e => e.Tipo == "USUARIO_ALTERADO");
        Assert.True(evento.Dados.GetProperty("senhaRedefinida").GetBoolean());
        Assert.DoesNotContain(SenhaNova, evento.DadosTexto, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Administrador_que_redefine_a_propria_senha_continua_na_sessao()
    {
        using var admin = await EntrarComoAdministradorAsync();

        using var resposta = await admin.Cliente.PutAsync(RotasDeUsuarios.Senha(admin.Usuario.Id), new PedidoDeNovaSenha(SenhaNova));
        using var sessao = await admin.Cliente.ObterSessaoAsync();

        Assert.Equal(HttpStatusCode.NoContent, resposta.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
    }

    [Fact]
    public async Task Desativar_encerra_a_sessao_impede_o_login_e_reativar_devolve_o_acesso()
    {
        using var admin = await EntrarComoAdministradorAsync();
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var id = tecnico.Usuario.Id;

        using var desativar = await admin.Cliente.PostarAsync(RotasDeUsuarios.Desativar(id), corpo: null);
        Assert.False((await ClienteDaApi.LerAsync<UsuarioDto>(desativar)).Ativo);
        using (var sessao = await tecnico.Cliente.ObterSessaoAsync())
        {
            Assert.Equal(HttpStatusCode.Unauthorized, sessao.StatusCode);
        }

        using (var login = await tecnico.Cliente.EntrarAsync(tecnico.Usuario.Login))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        }

        using var deNovo = await admin.Cliente.PostarAsync(RotasDeUsuarios.Desativar(id), corpo: null);
        Assert.Equal(HttpStatusCode.OK, deNovo.StatusCode);

        using var reativar = await admin.Cliente.PostarAsync(RotasDeUsuarios.Reativar(id), corpo: null);
        Assert.True((await ClienteDaApi.LerAsync<UsuarioDto>(reativar)).Ativo);
        using (var login = await tecnico.Cliente.EntrarAsync(tecnico.Usuario.Login))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        var eventos = await EventosDoUsuarioAsync(id);
        Assert.Equal(["USUARIO_DESATIVADO", "USUARIO_ALTERADO"], eventos.Select(e => e.Tipo));
        var ativo = eventos[1].Dados.GetProperty("alteracoes").GetProperty("ativo");
        Assert.Equal((false, true), (ativo.GetProperty("de").GetBoolean(), ativo.GetProperty("para").GetBoolean()));
    }

    [Fact]
    public async Task Administrador_nao_desativa_a_si_mesmo()
    {
        using var admin = await EntrarComoAdministradorAsync();

        using var resposta = await admin.Cliente.PostarAsync(RotasDeUsuarios.Desativar(admin.Usuario.Id), corpo: null);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("Você não pode desativar o próprio usuário.",
            (await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento))?.Detail);
        using var sessao = await admin.Cliente.ObterSessaoAsync();
        Assert.Equal(HttpStatusCode.OK, sessao.StatusCode);
    }

    [Fact]
    public async Task Usuario_inexistente_responde_404_em_todas_as_operacoes()
    {
        using var admin = await EntrarComoAdministradorAsync();
        const int Inexistente = int.MaxValue;

        using var obter = await admin.Cliente.GetAsync(RotasDeUsuarios.Usuario(Inexistente));
        using var alterar = await admin.Cliente.PutAsync(RotasDeUsuarios.Usuario(Inexistente),
            new PedidoDeAlteracaoDeUsuario("Nome", "login", "Tecnico", AtendeDemandas: false));
        using var senha = await admin.Cliente.PutAsync(RotasDeUsuarios.Senha(Inexistente), new PedidoDeNovaSenha(SenhaNova));
        using var desativar = await admin.Cliente.PostarAsync(RotasDeUsuarios.Desativar(Inexistente), corpo: null);
        using var reativar = await admin.Cliente.PostarAsync(RotasDeUsuarios.Reativar(Inexistente), corpo: null);

        Assert.All(new[] { obter, alterar, senha, desativar, reativar }, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
    }

    // ---------- Apoio ----------

    private Task<SessaoDeTeste> EntrarComoAdministradorAsync() =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Administrador);

    private static PedidoDeNovaDemanda NovaDemanda() => new("Demanda de teste", null, "Maria", "Financeiro");

    private static async Task<IDictionary<string, string[]>> ErrosAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento))!.Errors;
    }

    private Task<long> ContarUsuariosAsync(string login) =>
        UsuariosDeTeste.ContarAsync(_conexao, "select count(*) from usuarios where lower(login) = lower($1)", login);

    /// <summary>Eventos de cadastro de usuários feitos pelo autor (o login dele não conta).</summary>
    private Task<long> ContarEventosDeAsync(int autorId) =>
        UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where usuario_id = $1 and tipo like 'USUARIO_%'", autorId);

    private sealed record EventoDeUsuario(string Tipo, int? AutorId, string AutorNome, string? AutorPerfil, string DadosTexto)
    {
        public JsonElement Dados => JsonSerializer.Deserialize<JsonElement>(DadosTexto);
    }

    /// <summary>Eventos administrativos sobre o usuário (dados.usuarioId), na ordem em que ocorreram.</summary>
    private async Task<List<EventoDeUsuario>> EventosDoUsuarioAsync(int usuarioId)
    {
        await using var conexao = new NpgsqlConnection(_conexao);
        await conexao.OpenAsync(Cancelamento);
        await using var comando = new NpgsqlCommand(
            "select tipo, usuario_id, usuario_nome, usuario_perfil, dados::text from historico_eventos " +
            "where demanda_id is null and dados->>'usuarioId' = $1 order by id", conexao);
        comando.Parameters.Add(new NpgsqlParameter { Value = usuarioId.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        await using var leitor = await comando.ExecuteReaderAsync(Cancelamento);

        var eventos = new List<EventoDeUsuario>();
        while (await leitor.ReadAsync(Cancelamento))
        {
            eventos.Add(new EventoDeUsuario(
                leitor.GetString(0),
                leitor.IsDBNull(1) ? null : leitor.GetInt32(1),
                leitor.GetString(2),
                leitor.IsDBNull(3) ? null : leitor.GetString(3),
                leitor.GetString(4)));
        }

        return eventos;
    }
}
