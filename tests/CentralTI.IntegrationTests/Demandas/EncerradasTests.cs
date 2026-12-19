using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// RN-43 / CA-33 / WEB-05: a consulta de encerradas (<c>GET /api/demandas/encerradas</c>). Banco próprio do grupo,
/// semeado uma vez com encerradas de horários conhecidos (e demandas em aberto, que nunca aparecem); os testes só
/// leem, então os totais são exatos.
/// </summary>
[Collection(Grupo)]
public sealed class EncerradasTests(BancoDeTestes banco) : IAsyncLifetime
{
    public const string Grupo = "Encerradas";

    /// <summary>Encerradas antigas (setembro), só para encher mais de uma página.</summary>
    private const int Lote = 51;

    private static readonly SemaphoreSlim Trava = new(1, 1);
    private static Semeadas? _semeadas;

    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;

    private static Semeadas S => _semeadas!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoDoGrupoAsync(Grupo);
        await SemearAsync(_conexao);
        _fabrica = new FabricaApi(_conexao);
        _recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
    }

    public async ValueTask DisposeAsync()
    {
        _recepcao.Dispose();
        await _fabrica.DisposeAsync();
    }

    [Fact]
    public async Task Sem_filtro_traz_so_as_encerradas_das_mais_recentes_para_as_mais_antigas_com_o_total()
    {
        var pagina = await ConsultarAsync("");

        Assert.Equal((4 + Lote, 1, 50), (pagina.Total, pagina.Pagina, pagina.PorPagina));
        Assert.Equal([S.D, S.C, S.B, S.A], pagina.Demandas.Take(4).Select(d => d.Numero));
        Assert.Equal(50, pagina.Demandas.Count);
        Assert.All(pagina.Demandas, d => Assert.Contains(d.Status, new[] { "Concluida", "Cancelada" }));
        Assert.DoesNotContain(pagina.Demandas, d => S.EmAberto.Contains(d.Numero));
    }

    [Fact]
    public async Task A_segunda_pagina_traz_o_resto_e_uma_pagina_alem_do_fim_vem_vazia()
    {
        var primeira = await ConsultarAsync("?pagina=1");
        var segunda = await ConsultarAsync("?pagina=2");
        var alem = await ConsultarAsync("?pagina=3");

        Assert.Equal(4 + Lote - 50, segunda.Demandas.Count);
        Assert.Empty(primeira.Demandas.Select(d => d.Numero).Intersect(segunda.Demandas.Select(d => d.Numero)));
        Assert.Equal(S.Lote[0], segunda.Demandas[^1].Numero); // a mais antiga por último
        Assert.Equal((4 + Lote, 0), (alem.Total, alem.Demandas.Count));
    }

    [Fact]
    public async Task Periodo_pelo_encerramento_no_fuso_de_quem_consulta()
    {
        // 20/10 em Brasília (-03:00): a D foi encerrada às 02:30 UTC do dia 21, que ainda é dia 20 lá.
        var dia20 = await ConsultarAsync("?de=" + Q("2026-10-20T00:00:00-03:00") + "&ate=" + Q("2026-10-21T00:00:00-03:00"));

        Assert.Equal([S.D, S.C], dia20.Demandas.Select(d => d.Numero));
        Assert.Equal(2, dia20.Total);
    }

    [Fact]
    public async Task O_inicio_do_periodo_entra_e_o_fim_nao()
    {
        var desdeA = await ConsultarAsync("?de=" + Q(EncerradaA.ToString("O")));
        var ateA = await ConsultarAsync("?de=" + Q("2026-10-01T00:00:00Z") + "&ate=" + Q(EncerradaA.ToString("O")));

        Assert.Contains(S.A, desdeA.Demandas.Select(d => d.Numero));
        Assert.Equal(0, ateA.Total);
    }

    [Theory]
    [InlineData("?status=Cancelada&de=2026-10-01T00:00:00Z", "B")] // o lote de setembro também é de canceladas
    [InlineData("?status=Concluida", "D C A")]
    [InlineData("?cobranca=ACobrar", "D A")]        // a tela de cobranças (27/10/2026)
    [InlineData("?cobranca=CobrancaRealizada", "C")]
    [InlineData("?responsavel={tiago}", "D A")]
    [InlineData("?responsavel={bruna}", "C")]
    [InlineData("?solicitante=JULIANA", "C A")] // sem diferenciar maiúsculas
    [InlineData("?solicitante=%20prado%20", "A")] // espaços nas pontas não contam
    [InlineData("?busca=toner", "A")] // título
    [InlineData("?busca=50%25", "B")] // descrição; o % é texto, não curinga
    [InlineData("?busca=almox", "B")] // empresa
    [InlineData("?busca=souza", "C")] // solicitante
    [InlineData("?busca=_", "")] // o _ também é texto
    [InlineData("?busca=CARTUCHO", "A")] // como foi resolvido (ajuste de 26/10/2026)
    [InlineData("?busca=Juliana&status=Concluida&responsavel={tiago}", "A")] // CA-33: os filtros se somam
    public async Task Cada_filtro_traz_a_lista_e_o_total_certos(string filtros, string esperadas)
    {
        var consulta = filtros.Replace("{tiago}", S.Tiago.ToString(), StringComparison.Ordinal)
            .Replace("{bruna}", S.Bruna.ToString(), StringComparison.Ordinal);
        var nomes = new Dictionary<string, int> { ["A"] = S.A, ["B"] = S.B, ["C"] = S.C, ["D"] = S.D };
        var numeros = esperadas.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(n => nomes[n]).ToList();

        var pagina = await ConsultarAsync(consulta);

        Assert.Equal(numeros, pagina.Demandas.Select(d => d.Numero));
        Assert.Equal(numeros.Count, pagina.Total);
    }

    [Theory]
    [InlineData("", 250.40)] // A (150,50) + C (99,90); o lote e a D não têm valor
    [InlineData("?pagina=2", 250.40)] // a página 2 não tem a A nem a C, e a soma continua a de todas
    [InlineData("?responsavel={bruna}", 99.90)]
    [InlineData("?status=Cancelada", 0.0)]
    public async Task A_soma_do_valor_e_de_todas_as_encontradas_e_nao_so_da_pagina(string filtros, double esperada)
    {
        // Ajuste de 26/10/2026: o valor informado ao concluir, somado no filtro (a página tem só 50 das 55).
        var pagina = await ConsultarAsync(filtros.Replace("{bruna}", S.Bruna.ToString(), StringComparison.Ordinal));

        Assert.Equal((decimal)esperada, pagina.SomaDoValor);
    }

    [Fact]
    public async Task A_encerrada_vem_com_responsavel_quem_encerrou_e_quando()
    {
        var a = Assert.Single((await ConsultarAsync("?busca=toner")).Demandas);

        Assert.Equal(("Concluida", S.Tiago, "Tiago Ramos"), (a.Status, a.Responsavel!.Id, a.Responsavel.Nome));
        Assert.Equal(EncerradaA, a.EncerradaEm);
        Assert.NotNull(a.EncerradaPor);
        Assert.Equal((150.50m, "Cartucho trocado e impressora testada."), (a.Valor, a.Solucao));
    }

    [Theory]
    [InlineData(PerfilUsuario.Recepcao, false)]
    [InlineData(PerfilUsuario.Tecnico, false)]
    [InlineData(PerfilUsuario.Administrador, false)]
    [InlineData(PerfilUsuario.Administrador, true)]
    public async Task Todos_os_perfis_consultam(PerfilUsuario perfil, bool atendeDemandas)
    {
        using var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);

        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Encerradas + "?busca=toner");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(1, (await ClienteDaApi.LerAsync<PaginaDeEncerradasDto>(resposta)).Total);
    }

    [Fact]
    public async Task Sem_sessao_responde_401()
    {
        using var anonimo = ClienteDaApi.Criar(_fabrica);

        using var encerradas = await anonimo.GetAsync(RotasDeDemandas.Encerradas);
        using var responsaveis = await anonimo.GetAsync(RotasDeDemandas.ResponsaveisDeEncerradas);

        Assert.Equal((HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized), (encerradas.StatusCode, responsaveis.StatusCode));
    }

    [Theory]
    [InlineData("?de=2026-10-21T00:00:00Z&ate=2026-10-21T00:00:00Z", "ate")] // fim igual ao início
    [InlineData("?de=2026-10-21T00:00:00Z&ate=2026-10-20T00:00:00Z", "ate")]
    [InlineData("?status=AguardandoAtendimento", "status")] // só encerradas
    [InlineData("?status=concluida", "status")] // o nome exato
    [InlineData("?pagina=0", "pagina")]
    public async Task Filtro_invalido_responde_400_no_campo(string filtros, string campo)
    {
        using var resposta = await _recepcao.Cliente.GetAsync(RotasDeDemandas.Encerradas + filtros);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains(campo, await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Texto_longo_demais_no_filtro_responde_400()
    {
        using var resposta = await _recepcao.Cliente.GetAsync(RotasDeDemandas.Encerradas + "?busca=" + new string('x', 121));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Os_responsaveis_do_filtro_sao_so_os_das_encerradas_por_nome()
    {
        using var resposta = await _recepcao.Cliente.GetAsync(RotasDeDemandas.ResponsaveisDeEncerradas);
        var responsaveis = await ClienteDaApi.LerAsync<List<UsuarioResumoDto>>(resposta);

        // A Carla só tem uma demanda em atendimento; o lote não tem responsável.
        Assert.Equal([new UsuarioResumoDto(S.Bruna, "Bruna Carvalho"), new UsuarioResumoDto(S.Tiago, "Tiago Ramos")], responsaveis);
    }

    // ---------- Apoio ----------

    private static readonly DateTimeOffset EncerradaA = new(2026, 10, 5, 10, 0, 0, TimeSpan.Zero);

    private sealed record Semeadas(int Tiago, int Bruna, int A, int B, int C, int D, List<int> Lote, List<int> EmAberto);

    private async Task<PaginaDeEncerradasDto> ConsultarAsync(string filtros)
    {
        using var resposta = await _recepcao.Cliente.GetAsync(RotasDeDemandas.Encerradas + filtros);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await ClienteDaApi.LerAsync<PaginaDeEncerradasDto>(resposta);
    }

    private static string Q(string valor) => Uri.EscapeDataString(valor);

    private static async Task SemearAsync(string conexao)
    {
        await Trava.WaitAsync(TestContext.Current.CancellationToken);
        try
        {
            if (_semeadas is not null)
            {
                return;
            }

            var recepcao = await UsuariosDeTeste.CriarAsync(conexao, PerfilUsuario.Recepcao, nome: "Renata Lima");
            var tiago = await UsuariosDeTeste.CriarAsync(conexao, PerfilUsuario.Tecnico, nome: "Tiago Ramos");
            var bruna = await UsuariosDeTeste.CriarAsync(conexao, PerfilUsuario.Tecnico, nome: "Bruna Carvalho");
            var carla = await UsuariosDeTeste.CriarAsync(conexao, PerfilUsuario.Tecnico, nome: "Carla Dias");

            await using var contexto = UsuariosDeTeste.Contexto(conexao);
            Demanda Encerrada(StatusDemanda status, DateTimeOffset em, string titulo, string solicitante, string empresa,
                int? responsavel, string? descricao = null) => new()
            {
                Titulo = titulo,
                Descricao = descricao,
                Solicitante = solicitante,
                Empresa = empresa,
                Status = status,
                CriadaPorId = recepcao.Id,
                CriadaEm = em.AddHours(-2),
                ResponsavelId = responsavel,
                AssumidaEm = responsavel is null ? null : em.AddHours(-1),
                EncerradaEm = em,
                EncerradaPorId = recepcao.Id,
                Cobranca = status == StatusDemanda.Concluida ? EtapaDaCobranca.ACobrar : null,
            };

            var a = Encerrada(StatusDemanda.Concluida, EncerradaA, "Impressora do RH sem toner", "Juliana Prado", "Compras", tiago.Id);
            a.Valor = 150.50m;
            a.Solucao = "Cartucho trocado e impressora testada.";
            var b = Encerrada(StatusDemanda.Cancelada, new(2026, 10, 10, 15, 0, 0, TimeSpan.Zero), "Teclado falhando",
                "Marcos Lima", "Almoxarifado", null, descricao: "Falha em 50% das teclas");
            var c = Encerrada(StatusDemanda.Concluida, new(2026, 10, 20, 23, 30, 0, TimeSpan.Zero), "Sem acesso ao e-mail",
                "juliana souza", "Financeiro", bruna.Id);
            c.Cobranca = EtapaDaCobranca.CobrancaRealizada;
            c.Valor = 99.90m;
            var d = Encerrada(StatusDemanda.Concluida, new(2026, 10, 21, 2, 30, 0, TimeSpan.Zero), "Monitor piscando",
                "Pedro Alves", "Diretoria", tiago.Id);
            var lote = Enumerable.Range(1, Lote).Select(i => Encerrada(StatusDemanda.Cancelada,
                new DateTimeOffset(2026, 9, 1, 12, 0, 0, TimeSpan.Zero).AddHours(i), $"Antiga {i}", "Lote", "Arquivo", null)).ToList();
            var aguardando = new Demanda
            {
                Titulo = "Impressora do RH sem toner de novo",
                Solicitante = "Juliana Prado",
                Empresa = "Compras",
                CriadaPorId = recepcao.Id,
                CriadaEm = EncerradaA,
                ProximoAlertaEm = EncerradaA.AddMinutes(5),
            };
            var emAtendimento = new Demanda
            {
                Titulo = "Toner acabando",
                Solicitante = "Juliana Prado",
                Empresa = "Compras",
                Status = StatusDemanda.EmAtendimento,
                CriadaPorId = recepcao.Id,
                CriadaEm = EncerradaA,
                ResponsavelId = carla.Id,
                AssumidaEm = EncerradaA,
            };

            contexto.AddRange([a, b, c, d, .. lote, aguardando, emAtendimento]);
            await contexto.SaveChangesAsync(TestContext.Current.CancellationToken);
            _semeadas = new Semeadas(tiago.Id, bruna.Id, a.Id, b.Id, c.Id, d.Id,
                lote.Select(x => x.Id).ToList(), [aguardando.Id, emAtendimento.Id]);
        }
        finally
        {
            Trava.Release();
        }
    }
}
