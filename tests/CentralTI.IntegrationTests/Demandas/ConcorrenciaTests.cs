using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// Disputas reais: requisições disparadas juntas pela API, contra o PostgreSQL. Critério de saída do MVP:
/// nunca dois responsáveis, nunca duas ações incompatíveis aplicadas, e o histórico só com o que foi aplicado.
/// </summary>
public sealed class ConcorrenciaTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private Usuario _criador = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
        _criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Dez_atendentes_clicando_cinco_vezes_ao_mesmo_tempo_geram_um_responsavel_e_49_recusas()
    {
        // CONC-02 (CA-13): 9 técnicos e 1 administrador com "Atende demandas".
        var sessoes = new List<SessaoDeTeste>();
        for (var i = 1; i <= 9; i++)
        {
            sessoes.Add(await EntrarComoAsync(PerfilUsuario.Tecnico, nome: $"Técnico {i}"));
        }

        sessoes.Add(await EntrarComoAsync(PerfilUsuario.Administrador, atendeDemandas: true, nome: "Administrador Atendente"));
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);
        var cliques = await PrepararAsync(sessoes.SelectMany(s => Enumerable.Repeat(s, 5)));

        var respostas = await DispararAsync(cliques, (sessao, token) => sessao.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, token));

        try
        {
            var (vencedora, _) = Assert.Single(respostas, r => r.Resposta.StatusCode == HttpStatusCode.OK);
            Assert.Equal(49, respostas.Count(r => r.Resposta.StatusCode == HttpStatusCode.Conflict));
            foreach (var (sessao, recusa) in respostas.Where(r => r.Resposta.StatusCode == HttpStatusCode.Conflict))
            {
                Assert.Equal(
                    sessao == vencedora ? "Esta demanda já está com você." : $"Esta demanda já foi assumida por {vencedora.Usuario.Nome}.",
                    await DemandasDeTeste.MensagemAsync(recusa));
            }

            Assert.Equal(vencedora.Usuario.Id, (await DemandasDeTeste.LerAsync(_conexao, numero)).ResponsavelId);
            Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));
        }
        finally
        {
            Descartar(respostas.Select(r => r.Resposta));
            Descartar(sessoes);
        }
    }

    [Fact]
    public async Task Mil_disputas_entre_dois_tecnicos_nunca_geram_dois_responsaveis()
    {
        // CONC-03: critério de saída (1.000 repetições de CONC-01 sem dois responsáveis).
        const int Disputas = 1000;
        using var primeiro = await EntrarComoAsync(PerfilUsuario.Tecnico, nome: "Técnico A");
        using var segundo = await EntrarComoAsync(PerfilUsuario.Tecnico, nome: "Técnico B");
        var tokens = (Primeiro: await primeiro.Cliente.ObterTokenCsrfAsync(), Segundo: await segundo.Cliente.ObterTokenCsrfAsync());
        var numeros = await DemandasDeTeste.CriarVariasAsync(_conexao, _criador.Id, Disputas);
        var vencedores = new Dictionary<int, int>();
        var recusasCorretas = 0;

        foreach (var lote in numeros.Chunk(25))
        {
            var disputas = lote.Select(async numero =>
            {
                var a = primeiro.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, tokens.Primeiro);
                var b = segundo.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, tokens.Segundo);
                using var respostaA = await a;
                using var respostaB = await b;
                Assert.Equal(1, new[] { respostaA, respostaB }.Count(r => r.StatusCode == HttpStatusCode.OK));
                var (vencedor, perdedor) = respostaA.StatusCode == HttpStatusCode.OK ? (primeiro, respostaB) : (segundo, respostaA);
                Assert.Equal(HttpStatusCode.Conflict, perdedor.StatusCode);
                var esperado = $"Esta demanda já foi assumida por {vencedor.Usuario.Nome}.";
                return (numero, vencedor.Usuario.Id, recusaCorreta: await DemandasDeTeste.MensagemAsync(perdedor) == esperado);
            });

            foreach (var (numero, vencedorId, recusaCorreta) in await Task.WhenAll(disputas))
            {
                vencedores[numero] = vencedorId;
                recusasCorretas += recusaCorreta ? 1 : 0;
            }
        }

        Assert.Equal(Disputas, recusasCorretas);
        // No banco: cada demanda com o vencedor como responsável e exatamente um ACEITE (dele).
        var divergentes = await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from demandas d where d.id = any($1) and (d.status <> 'EmAtendimento' or d.versao <> 2 " +
            "or (select count(*) from historico_eventos e where e.demanda_id = d.id) <> 1 " +
            "or not exists (select 1 from historico_eventos e where e.demanda_id = d.id and e.tipo = 'ACEITE' and e.usuario_id = d.responsavel_id))",
            numeros.ToArray());
        Assert.Equal(0, divergentes);
        // E o responsável é, em todas, quem recebeu o 200.
        Assert.Equal(0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from unnest($1::int[], $2::int[]) as v(id, vencedor) join demandas d on d.id = v.id " +
            "where d.responsavel_id is distinct from v.vencedor",
            vencedores.Keys.ToArray(), vencedores.Values.ToArray()));
    }

    [Fact]
    public async Task Assumir_e_cancelar_ao_mesmo_tempo_aplica_so_uma_das_duas()
    {
        // CONC-04, CA-14: Em atendimento OU Cancelada (sem responsável), nunca as duas ações.
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var tokens = (Tecnico: await tecnico.Cliente.ObterTokenCsrfAsync(), Recepcao: await recepcao.Cliente.ObterTokenCsrfAsync());
        var numeros = await DemandasDeTeste.CriarVariasAsync(_conexao, _criador.Id, 50);

        foreach (var numero in numeros)
        {
            var assumir = tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, tokens.Tecnico);
            var cancelar = recepcao.Cliente.PostarAsync(RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(1), tokens.Recepcao);
            using var respostaAssumir = await assumir;
            using var respostaCancelar = await cancelar;

            Assert.Equal(1, new[] { respostaAssumir, respostaCancelar }.Count(r => r.StatusCode == HttpStatusCode.OK));
        }

        Assert.Equal(0, await ContarForaDoEsperadoAsync(numeros,
            "(d.status = 'EmAtendimento' and d.responsavel_id is not null and t.tipos = 'ACEITE') or " +
            "(d.status = 'Cancelada' and d.responsavel_id is null and t.tipos = 'CANCELAMENTO')"));
    }

    [Fact]
    public async Task Devolver_e_concluir_ao_mesmo_tempo_aplica_so_uma_das_duas()
    {
        // CONC-05: Aguardando OU Concluída; um evento aplicado e a outra ação recusada.
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var tokens = (Tecnico: await tecnico.Cliente.ObterTokenCsrfAsync(), Recepcao: await recepcao.Cliente.ObterTokenCsrfAsync());
        var numeros = new List<int>();
        for (var i = 0; i < 50; i++)
        {
            numeros.Add(await DemandasDeTeste.CriarAsync(_conexao, _criador.Id, StatusDemanda.EmAtendimento, tecnico.Usuario.Id));
        }

        foreach (var numero in numeros)
        {
            var concluir = tecnico.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1), tokens.Tecnico);
            var devolver = recepcao.Cliente.PostarAsync(RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(1), tokens.Recepcao);
            using var respostaConcluir = await concluir;
            using var respostaDevolver = await devolver;

            Assert.Equal(1, new[] { respostaConcluir, respostaDevolver }.Count(r => r.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, new[] { respostaConcluir, respostaDevolver }.Count(r => r.StatusCode == HttpStatusCode.Conflict));
        }

        Assert.Equal(0, await ContarForaDoEsperadoAsync(numeros,
            "(d.status = 'Concluida' and t.tipos = 'CONCLUSAO') or " +
            "(d.status = 'AguardandoAtendimento' and d.responsavel_id is null and t.tipos = 'DEVOLUCAO')"));
    }

    [Fact]
    public async Task Mesma_chave_enviada_varias_vezes_ao_mesmo_tempo_aplica_uma_vez_e_todas_recebem_a_mesma_resposta()
    {
        // CONC-08, RN-14: no Assumir e na criação.
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, _criador.Id);
        var tokenTecnico = await tecnico.Cliente.ObterTokenCsrfAsync();
        var tokenRecepcao = await recepcao.Cliente.ObterTokenCsrfAsync();
        var assumir = new PedidoDeAssumir(Guid.NewGuid().ToString());
        var criar = new PedidoDeNovaDemanda("Criada uma vez só", null, "Maria", "TI", Guid.NewGuid().ToString());

        var aceites = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            tecnico.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), assumir, tokenTecnico)));
        var criacoes = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ =>
            recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, criar, tokenRecepcao)));

        try
        {
            var demandasAceitas = await Task.WhenAll(aceites.Select(ClienteDaApi.LerAsync<DemandaDto>));
            Assert.All(demandasAceitas, d => Assert.Equal(demandasAceitas[0], d));
            Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero));

            var demandasCriadas = await Task.WhenAll(criacoes.Select(ClienteDaApi.LerAsync<DemandaDto>));
            Assert.All(demandasCriadas, d => Assert.Equal(demandasCriadas[0], d));
            Assert.Equal(1, await UsuariosDeTeste.ContarAsync(_conexao,
                "select count(*) from demandas where criada_por_id = $1", recepcao.Usuario.Id));
            Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, demandasCriadas[0].Numero));
        }
        finally
        {
            Descartar(aceites.Concat(criacoes));
        }
    }

    // ---------- Apoio ----------

    private Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, bool atendeDemandas = false, string? nome = null) =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas, nome);

    /// <summary>Busca antes o token de cada clique, para que os POSTs saiam juntos.</summary>
    private static async Task<List<(SessaoDeTeste Sessao, string Token)>> PrepararAsync(IEnumerable<SessaoDeTeste> cliques)
    {
        var preparados = new List<(SessaoDeTeste, string)>();
        foreach (var sessao in cliques)
        {
            preparados.Add((sessao, await sessao.Cliente.ObterTokenCsrfAsync()));
        }

        return preparados;
    }

    private static async Task<List<(SessaoDeTeste Sessao, HttpResponseMessage Resposta)>> DispararAsync(
        List<(SessaoDeTeste Sessao, string Token)> cliques, Func<SessaoDeTeste, string, Task<HttpResponseMessage>> requisicao)
    {
        // Todas as requisições começam antes de qualquer uma ser aguardada.
        var tarefas = cliques.Select(c => (c.Sessao, Tarefa: requisicao(c.Sessao, c.Token))).ToList();
        var respostas = new List<(SessaoDeTeste, HttpResponseMessage)>();
        foreach (var (sessao, tarefa) in tarefas)
        {
            respostas.Add((sessao, await tarefa));
        }

        return respostas;
    }

    /// <summary>Quantas demandas não terminaram num dos estados esperados (t.tipos = os tipos de evento gravados, em ordem).</summary>
    private Task<long> ContarForaDoEsperadoAsync(List<int> numeros, string esperado) =>
        UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from demandas d cross join lateral (select string_agg(e.tipo, ',' order by e.id) as tipos " +
            $"from historico_eventos e where e.demanda_id = d.id) t where d.id = any($1) and not ({esperado})",
            numeros.ToArray());

    private static void Descartar(IEnumerable<IDisposable> itens)
    {
        foreach (var item in itens)
        {
            item.Dispose();
        }
    }
}
