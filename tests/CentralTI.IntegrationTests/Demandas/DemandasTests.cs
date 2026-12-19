using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CentralTI.Application.Demandas;
using CentralTI.Application.Historico;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>Abertura (T1) e consulta de demandas pela API real, com PostgreSQL real.</summary>
public sealed class DemandasTests(BancoDeTestes banco) : IAsyncLifetime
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
    public async Task Recepcao_cria_demanda_aguardando_sem_responsavel_com_o_evento_de_criacao()
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var titulo = TituloUnico("Impressora sem papel");
        var antes = DateTimeOffset.UtcNow;

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base,
            new PedidoDeNovaDemanda(titulo, "Bandeja 2 vazia", "Maria", "Financeiro"));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criada = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal(RotasDeDemandas.Demanda(criada.Numero), resposta.Headers.Location?.OriginalString);
        Assert.Equal((titulo, "Bandeja 2 vazia", "Maria", "Financeiro"),
            (criada.Titulo, criada.Descricao, criada.Solicitante, criada.Empresa));
        Assert.Equal("AguardandoAtendimento", criada.Status);
        Assert.Equal(new UsuarioResumoDto(recepcao.Usuario.Id, recepcao.Usuario.Nome), criada.CriadaPor);
        Assert.InRange(criada.CriadaEm, antes.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
        Assert.Null(criada.Responsavel);
        Assert.Null(criada.AssumidaEm);
        Assert.Null(criada.EncerradaPor);
        Assert.Null(criada.EncerradaEm);

        using var consulta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Demanda(criada.Numero));
        Assert.Equal(criada, await ClienteDaApi.LerAsync<DemandaDto>(consulta));

        await using var contexto = UsuariosDeTeste.Contexto(_conexao);
        var evento = Assert.Single(await contexto.Set<HistoricoEvento>()
            .Where(e => e.DemandaId == criada.Numero).ToListAsync(Cancelamento));
        Assert.Equal(TipoEvento.Criacao, evento.Tipo);
        Assert.Equal(recepcao.Usuario.Id, evento.UsuarioId);
        Assert.Equal(recepcao.Usuario.Nome, evento.UsuarioNome);
        Assert.Equal(PerfilUsuario.Recepcao, evento.UsuarioPerfil);
        Assert.Null(evento.StatusAnterior);
        Assert.Equal(StatusDemanda.AguardandoAtendimento, evento.StatusNovo);
        Assert.Equal(criada.CriadaEm, evento.OcorridoEm);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Administrador_cria_demanda_com_ou_sem_atende_demandas(bool atendeDemandas)
    {
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador, atendeDemandas);

        using var resposta = await administrador.Cliente.PostarAsync(RotasDeDemandas.Base, NovaDemandaValida());

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        Assert.Equal(administrador.Usuario.Id, (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).CriadaPor.Id);
    }

    [Fact]
    public async Task Tecnico_nao_cria_demanda_e_nada_e_gravado()
    {
        // CA-02, SEG-02
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Base, NovaDemandaValida());

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.Equal("Sem permissão para esta ação.",
            (await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento))?.Detail);
        Assert.Equal(0, await ContarDemandasDeAsync(tecnico.Usuario.Id));
    }

    [Fact]
    public async Task Sem_sessao_nao_cria_nem_consulta()
    {
        using var cliente = ClienteDaApi.Criar(_fabrica);

        using var criar = await cliente.PostarAsync(RotasDeDemandas.Base, NovaDemandaValida());
        using var consultar = await cliente.GetAsync(RotasDeDemandas.Demanda(1));

        Assert.Equal(HttpStatusCode.Unauthorized, criar.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, consultar.StatusCode);
    }

    [Theory]
    // CA-04, SEG-03: sem título, sem solicitante, sem empresa; título com 2 e com 121 caracteres.
    [InlineData("", "Maria", "Financeiro", null, "titulo", "Informe o título.")]
    [InlineData("   ", "Maria", "Financeiro", null, "titulo", "Informe o título.")]
    [InlineData("AB", "Maria", "Financeiro", null, "titulo", "O título deve ter entre 3 e 120 caracteres.")]
    [InlineData("121", "Maria", "Financeiro", null, "titulo", "O título deve ter entre 3 e 120 caracteres.")]
    [InlineData("Título válido", "", "Financeiro", null, "solicitante", "Informe o solicitante.")]
    [InlineData("Título válido", "M", "Financeiro", null, "solicitante", "O solicitante deve ter entre 2 e 120 caracteres.")]
    [InlineData("Título válido", "Maria", "", null, "empresa", "Informe a empresa.")]
    [InlineData("Título válido", "Maria", "F", null, "empresa", "A empresa deve ter entre 2 e 120 caracteres.")]
    [InlineData("Título válido", "Maria", "Financeiro", "2001", "descricao", "A descrição tem no máximo 2.000 caracteres.")]
    public async Task Campo_invalido_devolve_erro_no_campo_e_nada_e_gravado(
        string titulo, string solicitante, string empresa, string? descricao, string campo, string mensagem)
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base,
            new PedidoDeNovaDemanda(Expandir(titulo), Expandir(descricao), solicitante, empresa));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento))!.Errors;
        var (campoComErro, mensagens) = Assert.Single(erros);
        Assert.Equal(campo, campoComErro);
        Assert.Equal(mensagem, Assert.Single(mensagens));
        Assert.Equal(0, await ContarDemandasDeAsync(recepcao.Usuario.Id));
    }

    [Fact]
    public async Task Sem_nenhum_campo_devolve_os_tres_erros_de_uma_vez()
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new { });

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var erros = (await resposta.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento))!.Errors;
        Assert.Equal(["empresa", "solicitante", "titulo"], erros.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Limites_validos_sao_aceitos_e_os_espacos_nas_pontas_sao_removidos()
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);

        using var minimos = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base,
            new PedidoDeNovaDemanda("  Abc  ", "   ", " Jo ", " TI "));
        using var maximos = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda(
            new string('t', 120), new string('d', 2000), new string('s', 120), new string('l', 120)));

        var curta = await ClienteDaApi.LerAsync<DemandaDto>(minimos);
        Assert.Equal(("Abc", (string?)null, "Jo", "TI"), (curta.Titulo, curta.Descricao, curta.Solicitante, curta.Empresa));
        var longa = await ClienteDaApi.LerAsync<DemandaDto>(maximos);
        Assert.Equal((120, 2000, 120, 120),
            (longa.Titulo.Length, longa.Descricao!.Length, longa.Solicitante.Length, longa.Empresa.Length));
    }

    [Fact]
    public async Task Html_e_script_sao_guardados_e_devolvidos_como_texto_literal()
    {
        // SEG-04, lado do servidor: nada é interpretado nem "limpo"; as telas exibem como texto puro (RN-06).
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        const string Script = "<script>alert('x')</script> & <b>negrito</b>";

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base,
            new PedidoDeNovaDemanda("Teste <i>html</i>", Script, "<Maria>", "Empresa & Cia"));
        var criada = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        using var consulta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Demanda(criada.Numero));
        var lida = await ClienteDaApi.LerAsync<DemandaDto>(consulta);

        Assert.Equal("application/json", consulta.Content.Headers.ContentType?.MediaType);
        Assert.Equal(("Teste <i>html</i>", Script, "<Maria>", "Empresa & Cia"),
            (lida.Titulo, lida.Descricao, lida.Solicitante, lida.Empresa));
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, false)]
    [InlineData(PerfilUsuario.Tecnico, false)]
    [InlineData(PerfilUsuario.Administrador, false)]
    [InlineData(PerfilUsuario.Administrador, true)]
    public async Task Todos_os_perfis_consultam_a_demanda(PerfilUsuario perfil, bool atendeDemandas)
    {
        var numero = await CriarDemandaAsync();
        using var sessao = await EntrarComoAsync(perfil, atendeDemandas);

        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Demanda(numero));

        Assert.Equal(numero, (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero);
    }

    [Fact]
    public async Task Demanda_inexistente_responde_404()
    {
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);

        using var resposta = await tecnico.Cliente.GetAsync(RotasDeDemandas.Demanda(int.MaxValue));

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
        Assert.Equal("Demanda não encontrada.", (await resposta.Content.ReadFromJsonAsync<ProblemDetails>(Cancelamento))?.Detail);
    }

    [Fact]
    public async Task A_demanda_nao_tem_nenhum_campo_de_prioridade()
    {
        // CA-21 / ALR-09, lado da API e do banco
        var numero = await CriarDemandaAsync();
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);

        using var resposta = await recepcao.Cliente.GetAsync(RotasDeDemandas.Demanda(numero));
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(Cancelamento));

        Assert.Equal(
            ["assumidaEm", "cobranca", "contato", "criadaEm", "criadaPor", "descricao", "empresa", "encerradaEm", "encerradaPor",
             "local", "numero", "responsavel", "solicitante", "solucao", "status", "titulo", "valor", "versao"],
            json.RootElement.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from information_schema.columns where table_schema = 'public' and column_name like '%priori%'"));
    }

    [Fact]
    public async Task Criacao_reenviada_com_a_mesma_chave_cria_uma_demanda_so_e_repete_a_resposta()
    {
        // RN-14 (ex.: duplo clique em "Criar" no painel). A versão simultânea está nos testes de concorrência.
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var pedido = new PedidoDeNovaDemanda("Duplo clique", null, "Maria", "TI", Guid.NewGuid().ToString());

        using var primeira = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, pedido);
        using var segunda = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, pedido);

        Assert.Equal(await ClienteDaApi.LerAsync<DemandaDto>(primeira), await ClienteDaApi.LerAsync<DemandaDto>(segunda));
        Assert.Equal(1, await ContarDemandasDeAsync(recepcao.Usuario.Id));
    }

    [Fact]
    public async Task Se_o_evento_de_criacao_falha_a_demanda_tambem_nao_e_gravada()
    {
        // RN-12: a demanda e o evento CRIACAO são gravados juntos, ou nenhum dos dois.
        var recepcao = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var demandas = escopo.ServiceProvider.GetRequiredService<ServicoDeDemandas>();
        var autorQueQuebraOEvento = new Autor(recepcao.Id, new string('x', 200), recepcao.Perfil); // usuario_nome: até 120

        await Assert.ThrowsAnyAsync<DbUpdateException>(() =>
            demandas.CriarAsync(new NovaDemanda("Atomicidade", null, "Maria", "Financeiro"), autorQueQuebraOEvento, Cancelamento));

        Assert.Equal(0, await ContarDemandasDeAsync(recepcao.Id));
    }

    // ---------- Apoio ----------

    private Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, bool atendeDemandas = false) =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);

    private static string TituloUnico(string prefixo) => $"{prefixo} {Guid.NewGuid():N}";

    private static PedidoDeNovaDemanda NovaDemandaValida() =>
        new(TituloUnico("Sem acesso ao sistema"), null, "João", "Recepção");

    /// <summary>"121" vira um texto de 121 caracteres; "2001", de 2.001. O resto fica como está.</summary>
    private static string? Expandir(string? valor) => valor switch
    {
        "121" => new string('a', 121),
        "2001" => new string('a', 2001),
        _ => valor,
    };

    private async Task<int> CriarDemandaAsync()
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, NovaDemandaValida());
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }

    /// <summary>Cada teste usa um usuário novo: as demandas dele são só as que o teste criou.</summary>
    private Task<long> ContarDemandasDeAsync(int usuarioId) =>
        UsuariosDeTeste.ContarAsync(_conexao, "select count(*) from demandas where criada_por_id = $1", usuarioId);
}
