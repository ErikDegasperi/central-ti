using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>T3 concluir, T4 devolver à fila, T5 cancelar e os estados finais, pela API real, com PostgreSQL real.</summary>
public sealed class TransicoesTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private Usuario _criador = null!;

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
        _criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    // ---------- Concluir ----------

    [Fact]
    public async Task Responsavel_conclui_a_sua_demanda()
    {
        // FIM-01
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(tecnico.Usuario);

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));

        var concluida = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal("Concluida", concluida.Status);
        Assert.Equal(tecnico.Usuario.Id, concluida.EncerradaPor?.Id);
        Assert.Equal(tecnico.Usuario.Id, concluida.Responsavel?.Id);
        Assert.NotNull(concluida.EncerradaEm);
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal((TipoEvento.Conclusao, tecnico.Usuario.Id), (evento.Tipo, evento.UsuarioId));
        Assert.Equal((StatusDemanda.EmAtendimento, StatusDemanda.Concluida), (evento.StatusAnterior, evento.StatusNovo));
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, false)]
    [InlineData(PerfilUsuario.Administrador, false)]
    [InlineData(PerfilUsuario.Administrador, true)]
    public async Task Recepcao_e_administrador_concluem_a_demanda_de_um_tecnico_e_o_evento_registra_quem_executou(
        PerfilUsuario perfil, bool atendeDemandas)
    {
        // FIM-02, FIM-03, C5
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Técnico Responsável");
        var numero = await EmAtendimentoAsync(tecnico);
        using var executor = await EntrarComoAsync(perfil, atendeDemandas);

        using var resposta = await executor.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));

        var concluida = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal(("Concluida", executor.Usuario.Id, tecnico.Id), (concluida.Status, concluida.EncerradaPor?.Id, concluida.Responsavel?.Id));
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal((executor.Usuario.Id, perfil), (evento.UsuarioId, evento.UsuarioPerfil));
        Assert.Equal("Técnico Responsável", Dados(evento).GetProperty("responsavel").GetProperty("nome").GetString());
    }

    [Fact]
    public async Task Tecnico_que_nao_e_o_responsavel_nao_conclui()
    {
        // FIM-04, CA-18
        var responsavel = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(responsavel);
        using var outro = await EntrarComoAsync(PerfilUsuario.Tecnico);

        using var resposta = await outro.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        Assert.StartsWith("Sem permissão para esta ação", await DemandasDeTeste.MensagemAsync(resposta), StringComparison.Ordinal);
        await AssertInalteradaAsync(numero, StatusDemanda.EmAtendimento);
    }

    [Fact]
    public async Task Tecnico_que_conclui_a_demanda_que_acabou_de_ser_devolvida_recebe_o_motivo_e_nao_sem_permissao()
    {
        // O lado perdedor da disputa CONC-05, de forma determinística: a recusa é pelo estado (409), não por permissão.
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var numero = await EmAtendimentoAsync(tecnico.Usuario);
        using (var devolucao = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1)))
        {
            devolucao.EnsureSuccessStatusCode();
        }

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));

        await AssertConflitoAsync(resposta, "Só é possível concluir uma demanda em atendimento.");
    }

    [Fact]
    public async Task Demanda_aguardando_nao_pode_ser_concluida()
    {
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));

        await AssertConflitoAsync(resposta, "Só é possível concluir uma demanda em atendimento.");
        await AssertInalteradaAsync(numero, StatusDemanda.AguardandoAtendimento);
    }

    [Fact]
    public async Task Versao_desatualizada_e_recusada_e_versao_ausente_e_erro_no_campo()
    {
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(tecnico.Usuario);

        using var desatualizada = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(7));
        using var ausente = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new { });

        await AssertConflitoAsync(desatualizada, "Esta demanda mudou desde a última atualização. Atualize e tente de novo.");
        Assert.Equal(HttpStatusCode.BadRequest, ausente.StatusCode);
        Assert.Contains("versao", (await ausente.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento))!.Errors.Keys);
        await AssertInalteradaAsync(numero, StatusDemanda.EmAtendimento);
    }

    // ---------- Devolver à fila ----------

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, null)]
    [InlineData(PerfilUsuario.Recepcao, "Técnico saiu mais cedo")]
    [InlineData(PerfilUsuario.Administrador, null)]
    public async Task Recepcao_e_administrador_devolvem_a_fila_registrando_o_tecnico_anterior(PerfilUsuario perfil, string? motivo)
    {
        // FIL-01, FIL-02, FIL-03
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico, nome: "Técnico Anterior");
        var numero = await EmAtendimentoAsync(tecnico);
        using var executor = await EntrarComoAsync(perfil);

        using var resposta = await executor.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1, motivo));

        var devolvida = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal(("AguardandoAtendimento", (UsuarioResumoDto?)null, (DateTimeOffset?)null, 2),
            (devolvida.Status, devolvida.Responsavel, devolvida.AssumidaEm, devolvida.Versao));
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal((TipoEvento.Devolucao, executor.Usuario.Id), (evento.Tipo, evento.UsuarioId));
        Assert.Equal((StatusDemanda.EmAtendimento, StatusDemanda.AguardandoAtendimento), (evento.StatusAnterior, evento.StatusNovo));
        var dados = Dados(evento);
        Assert.Equal((tecnico.Id, "Técnico Anterior"),
            (dados.GetProperty("tecnicoAnterior").GetProperty("id").GetInt32(), dados.GetProperty("tecnicoAnterior").GetProperty("nome").GetString()));
        Assert.Equal(motivo, dados.GetProperty("motivo").GetString());
    }

    [Fact]
    public async Task Devolver_descarta_os_lembrar_em_1_hora_da_demanda()
    {
        // S13, ADI-10 (a parte do banco; o realerta entra na Etapa 8)
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var adiou = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(tecnico);
        var outra = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);
        await using (var contexto = UsuariosDeTeste.Contexto(_conexao))
        {
            contexto.AddRange(
                new AlertaTecnico { DemandaId = numero, TecnicoId = adiou.Id, LembrarAte = DateTimeOffset.UtcNow.AddMinutes(30) },
                new AlertaTecnico { DemandaId = outra, TecnicoId = adiou.Id, LembrarAte = DateTimeOffset.UtcNow.AddMinutes(30) });
            await contexto.SaveChangesAsync(Cancelamento);
        }

        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1));

        resposta.EnsureSuccessStatusCode();
        Assert.Equal(0, await ContarLembretesAsync(numero));
        Assert.Equal(1, await ContarLembretesAsync(outra));
    }

    [Fact]
    public async Task Tecnico_nao_devolve_nem_a_propria_demanda()
    {
        // FIL-04, CA-17
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(tecnico.Usuario);

        using var resposta = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1));

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
        await AssertInalteradaAsync(numero, StatusDemanda.EmAtendimento);
    }

    [Fact]
    public async Task Depois_de_devolvida_outro_tecnico_assume()
    {
        // FIL-05, CA-16
        var anterior = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(anterior);
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var novo = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using (var devolucao = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1)))
        {
            devolucao.EnsureSuccessStatusCode();
        }

        using var resposta = await novo.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);

        Assert.Equal(novo.Usuario.Id, (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Responsavel?.Id);
    }

    [Fact]
    public async Task Demanda_aguardando_nao_pode_ser_devolvida_e_motivo_longo_e_erro_no_campo()
    {
        // FIL-06
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);

        using var aguardando = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1));
        using var longo = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1, new string('m', 501)));

        await AssertConflitoAsync(aguardando, "Só é possível devolver à fila uma demanda em atendimento.");
        Assert.Equal("O motivo tem no máximo 500 caracteres.",
            Assert.Single((await longo.Content.ReadFromJsonAsync<HttpValidationProblemDetails>(Cancelamento))!.Errors["motivo"]));
        await AssertInalteradaAsync(numero, StatusDemanda.AguardandoAtendimento);
    }

    // ---------- Cancelar ----------

    [Fact]
    public async Task Recepcao_cancela_demanda_aguardando_sem_motivo_e_ela_continua_consultavel()
    {
        // FIM-05, CA-19 (a parte da demanda; os pop-ups entram na Etapa 8)
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);

        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(1));

        var cancelada = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal(("Cancelada", recepcao.Usuario.Id, (UsuarioResumoDto?)null), (cancelada.Status, cancelada.EncerradaPor?.Id, cancelada.Responsavel));
        Assert.Equal(cancelada, await DemandasDeTeste.ConsultarAsync(recepcao.Cliente, numero));
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal((TipoEvento.Cancelamento, StatusDemanda.AguardandoAtendimento, StatusDemanda.Cancelada),
            (evento.Tipo, evento.StatusAnterior, evento.StatusNovo));
        Assert.Equal(JsonValueKind.Null, Dados(evento).GetProperty("motivo").ValueKind);
    }

    [Fact]
    public async Task Administrador_cancela_demanda_em_atendimento_com_motivo_e_o_responsavel_fica_registrado()
    {
        // FIM-06
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await EmAtendimentoAsync(tecnico);
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador);

        using var resposta = await administrador.Cliente.PostarAsync(RotasDeDemandas.Cancelar(numero),
            new PedidoDeCancelamento(1, "  Solicitante resolveu sozinho  "));

        var cancelada = await ClienteDaApi.LerAsync<DemandaDto>(resposta);
        Assert.Equal(("Cancelada", tecnico.Id), (cancelada.Status, cancelada.Responsavel?.Id));
        var evento = Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        Assert.Equal(StatusDemanda.EmAtendimento, evento.StatusAnterior);
        Assert.Equal("Solicitante resolveu sozinho", Dados(evento).GetProperty("motivo").GetString());
        Assert.Equal(tecnico.Id, Dados(evento).GetProperty("responsavel").GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Tecnico_nao_cancela()
    {
        // FIM-07, CA-03
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var aguardando = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);
        var propria = await EmAtendimentoAsync(tecnico.Usuario);

        using var naFila = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Cancelar(aguardando), new PedidoDeCancelamento(1));
        using var sua = await tecnico.Cliente.PostarAsync(RotasDeDemandas.Cancelar(propria), new PedidoDeCancelamento(1));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden), (naFila.StatusCode, sua.StatusCode));
        await AssertInalteradaAsync(aguardando, StatusDemanda.AguardandoAtendimento);
        await AssertInalteradaAsync(propria, StatusDemanda.EmAtendimento);
    }

    // ---------- Estados finais ----------

    [Theory]
    [InlineData(StatusDemanda.Concluida, "Esta demanda já foi concluída.")]
    [InlineData(StatusDemanda.Cancelada, "Esta demanda já foi cancelada.")]
    public async Task Nada_altera_uma_demanda_encerrada(StatusDemanda status, string mensagem)
    {
        // FIM-08, CA-20, RN-10. Reabrir não existe (ver a lista de rotas).
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, status, responsavelId: tecnico.Id);
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador, atendeDemandas: true);
        var antes = await DemandasDeTeste.LerAsync(_conexao, numero);

        using var assumir = await administrador.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), corpo: null);
        using var concluir = await administrador.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1));
        using var devolver = await administrador.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1));
        using var cancelar = await administrador.Cliente.PostarAsync(RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(1));

        await AssertConflitoAsync(assumir, "Esta demanda não está mais disponível.");
        await AssertConflitoAsync(concluir, mensagem);
        await AssertConflitoAsync(devolver, mensagem);
        await AssertConflitoAsync(cancelar, mensagem);
        var depois = await DemandasDeTeste.LerAsync(_conexao, numero);
        Assert.Equal((antes.Status, antes.Versao, antes.ResponsavelId, antes.EncerradaEm, antes.EncerradaPorId),
            (depois.Status, depois.Versao, depois.ResponsavelId, depois.EncerradaEm, depois.EncerradaPorId));
        Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    // ---------- Ciclo e rotas ----------

    [Fact]
    public async Task Ciclo_criar_assumir_devolver_assumir_concluir_tem_um_evento_por_passo_com_autor_e_horario()
    {
        // SEG-07 / CA-32 (sem Não pegar e Lembrar em 1 hora, que entram na Etapa 8)
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var primeiro = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var segundo = await EntrarComoAsync(PerfilUsuario.Tecnico);

        using var criacao = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda("Ciclo completo", null, "Maria", "TI"));
        var numero = (await ClienteDaApi.LerAsync<DemandaDto>(criacao)).Numero;
        await PassoAsync(primeiro, RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(recepcao, RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(2, "Técnico chamado para outra urgência"));
        await PassoAsync(segundo, RotasDeDemandas.Assumir(numero), null);
        var final = await PassoAsync(segundo, RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(4));

        Assert.Equal(("Concluida", 5), (final.Status, final.Versao));
        var eventos = await DemandasDeTeste.EventosAsync(_conexao, numero);
        Assert.Equal(
            [
                (TipoEvento.Criacao, recepcao.Usuario.Id, (StatusDemanda?)null, StatusDemanda.AguardandoAtendimento),
                (TipoEvento.Aceite, primeiro.Usuario.Id, StatusDemanda.AguardandoAtendimento, StatusDemanda.EmAtendimento),
                (TipoEvento.Devolucao, recepcao.Usuario.Id, StatusDemanda.EmAtendimento, StatusDemanda.AguardandoAtendimento),
                (TipoEvento.Aceite, segundo.Usuario.Id, StatusDemanda.AguardandoAtendimento, StatusDemanda.EmAtendimento),
                (TipoEvento.Conclusao, segundo.Usuario.Id, StatusDemanda.EmAtendimento, StatusDemanda.Concluida),
            ],
            eventos.Select(e => (e.Tipo, e.UsuarioId!.Value, e.StatusAnterior, e.StatusNovo!.Value)));
        Assert.All(eventos, e => Assert.False(string.IsNullOrEmpty(e.UsuarioNome)));
        Assert.Equal(eventos.Select(e => e.OcorridoEm).Order(), eventos.Select(e => e.OcorridoEm));
    }

    [Fact]
    public void Nao_existe_transferir_atribuir_reabrir_nem_excluir_demanda()
    {
        // FIL-07, §2: só estas rotas existem para demandas. Corrigir os dados (editar) entrou em 19/12/2026, a pedido do usuário.
        var rotas = _fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith(RotasDeDemandas.Base, StringComparison.Ordinal))
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(m => $"{m} {e.RoutePattern.RawText!.TrimEnd('/')}")) // o grupo gera "/api/demandas/"
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "GET /api/demandas/encerradas",
                "GET /api/demandas/encerradas/responsaveis",
                "GET /api/demandas/fila",
                "GET /api/demandas/{numero:int}",
                "GET /api/demandas/{numero:int}/acoes/{chave}",
                "GET /api/demandas/{numero:int}/historico",
                "POST /api/demandas",
                "POST /api/demandas/{numero:int}/assumir",
                "POST /api/demandas/{numero:int}/cancelar",
                "POST /api/demandas/{numero:int}/cobranca", // só a etapa da cobrança da concluída (27/10/2026)
                "POST /api/demandas/{numero:int}/concluir",
                "POST /api/demandas/{numero:int}/devolver",
                "POST /api/demandas/{numero:int}/editar", // corrigir os dados da demanda em aberto (19/12/2026)
                "POST /api/demandas/{numero:int}/lembrar-em-1-hora",
                "POST /api/demandas/{numero:int}/nao-pegar",
            ],
            rotas);
    }

    // ---------- Apoio ----------

    private Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, bool atendeDemandas = false) =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);

    /// <summary>Demanda em atendimento com o técnico informado (versão 1).</summary>
    private Task<int> EmAtendimentoAsync(Usuario tecnico) =>
        DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.EmAtendimento, tecnico.Id);

    private static async Task<DemandaDto> PassoAsync(SessaoDeTeste sessao, string rota, object? corpo)
    {
        using var resposta = await sessao.Cliente.PostarAsync(rota, corpo);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task AssertConflitoAsync(HttpResponseMessage resposta, string mensagem)
    {
        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(mensagem, await DemandasDeTeste.MensagemAsync(resposta));
    }

    /// <summary>Recusada = nada mudou: mesmo estado, mesma versão e nenhum evento.</summary>
    private async Task AssertInalteradaAsync(int numero, StatusDemanda status)
    {
        var demanda = await DemandasDeTeste.LerAsync(_conexao, numero);
        Assert.Equal((status, 1), (demanda.Status, demanda.Versao));
        Assert.Empty(await DemandasDeTeste.EventosAsync(_conexao, numero));
    }

    private Task<long> ContarLembretesAsync(int numero) =>
        UsuariosDeTeste.ContarAsync(_conexao, "select count(*) from alertas_tecnico where demanda_id = $1", numero);

    private static JsonElement Dados(HistoricoEvento evento) => JsonSerializer.Deserialize<JsonElement>(evento.Dados);
}
