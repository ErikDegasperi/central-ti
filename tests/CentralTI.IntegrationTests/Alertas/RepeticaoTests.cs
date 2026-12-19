using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Alertas;

/// <summary>
/// O agendador (§5): repetição e "Lembrar em 1 hora", com o relógio do servidor controlado pelo teste e a
/// verificação chamada nos minutos do roteiro, como o agendador faria a cada 5 segundos. Usa o banco do grupo
/// <see cref="AlertasDeTeste.Grupo"/> (a verificação processa todas as demandas do banco): as conferências são
/// sempre por demanda.
/// </summary>
[Collection(AlertasDeTeste.Grupo)]
public sealed class RepeticaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private const string Criacao = OrigensDoAlerta.Criacao;
    private const string Repeticao = OrigensDoAlerta.Repeticao;
    private const string FimDoLembrar = OrigensDoAlerta.FimDoLembrar;

    // Segundos inteiros e perto do horário real (a sessão e a proteção de dados também leem o relógio do servidor).
    private static readonly DateTimeOffset Inicio =
        new(DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private readonly List<IAsyncDisposable> _conexoes = [];
    private readonly List<IDisposable> _sessoes = [];
    private string _conexao = "";
    private FabricaApi _fabrica = null!;
    private SessaoDeTeste _recepcao = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoDoGrupoAsync(AlertasDeTeste.Grupo);
        await AlertasDeTeste.DefinirIntervaloAsync(_conexao, 5);
        _fabrica = new FabricaApi(_conexao, _relogio);
        _recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        _sessoes.Add(_recepcao);
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var conexao in _conexoes)
        {
            await conexao.DisposeAsync();
        }

        _sessoes.ForEach(s => s.Dispose());
        await _fabrica.DisposeAsync();
    }

    [Fact]
    public async Task Repete_a_cada_intervalo_para_todos_sem_limite_e_para_quando_alguem_assume()
    {
        // CA-07, ALR-02 (sem limite), ALR-06 (para ao assumir), RN-47 (cada apresentação com identificador próprio).
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var numero = await CriarAsync(M(0));

        var recebidos = await ProcessarNosMinutosAsync(numero, [M(4, 59), M(5), M(9), M(10), M(15)], t1, t2);

        Assert.All(recebidos, r => Assert.Equal([(M(5), Repeticao), (M(10), Repeticao), (M(15), Repeticao)], r));
        Assert.All(t1.AlertasDa(numero), a => Assert.Equal(1, a.Versao));
        Assert.Equal(4, t1.AlertasDa(numero).Select(a => a.Id).Distinct().Count()); // criação + 3 repetições

        await PassoAsync(t1, M(17), RotasDeDemandas.Assumir(numero), null);
        Assert.All(await ProcessarNosMinutosAsync(numero, [M(20), M(25)], t1, t2), r => Assert.Empty(r));
        Assert.Null(await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
    }

    [Fact]
    public async Task Correcao_nao_alerta_e_a_repeticao_seguinte_mostra_os_dados_novos()
    {
        // Pedido do usuário em 19/12/2026: corrigir não alerta todos de novo (como cancelar e criar outra faria); a
        // repetição prevista continua a mesma e já leva os dados corrigidos (o pop-up aberto se atualiza com ela).
        var t1 = await ConectarAsync();
        var numero = await CriarAsync(M(0));

        await PassoAsync(_recepcao, M(2), RotasDeDemandas.Editar(numero),
            new PedidoDeEdicao(1, "Sem internet", "Cabo desconectado", "Paulo", "Recepção", "Sala 3", "ramal 214"));
        var recebidos = await ProcessarNosMinutosAsync(numero, [M(2), M(4, 59), M(5)], t1);

        Assert.Equal([(M(5), Repeticao)], Assert.Single(recebidos));
        var repeticao = t1.AlertasDa(numero)[^1];
        Assert.Equal(("Sala 3", "ramal 214", 2), (repeticao.Local, repeticao.Contato, repeticao.Versao));
    }

    [Fact]
    public async Task Nao_pegar_nao_impede_as_repeticoes()
    {
        // CA-08 / ALR-04 (C2). O segundo técnico não respondeu ("Não consigo pegar" saiu em 26/10/2026).
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1, M(1), RotasDeDemandas.NaoPegar(numero), null);

        var recebidos = await ProcessarNosMinutosAsync(numero, [M(5), M(10)], t1, t2);

        Assert.All(recebidos, r => Assert.Equal([(M(5), Repeticao), (M(10), Repeticao)], r));
    }

    [Fact]
    public async Task Ocupado_nao_recebe_a_repeticao_e_volta_a_receber_na_seguinte_depois_de_concluir()
    {
        // Ajuste de 26/10/2026: quem está em atendimento não recebe alertas; ao concluir, volta a receber na próxima
        // repetição (escolha do usuário: não na hora).
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var dele = await CriarAsync(M(0));
        await PassoAsync(t1, M(0), RotasDeDemandas.Assumir(dele), null);
        var numero = await CriarAsync(M(1));

        var ocupado = await ProcessarNosMinutosAsync(numero, [M(6)], t1, t2);
        await PassoAsync(t1, M(7), RotasDeDemandas.Concluir(dele), new PedidoDeConclusao(2));
        var livre = await ProcessarNosMinutosAsync(numero, [M(11)], t1, t2);

        Assert.Empty(ocupado[0]);
        Assert.Equal([(M(6), Repeticao)], ocupado[1]);
        Assert.All(livre, r => Assert.Equal([(M(11), Repeticao)], r));
        Assert.DoesNotContain(t1.Conexao.AlertasDa(numero), a => a.Origem == OrigensDoAlerta.Criacao); // nem a da criação
    }

    [Fact]
    public async Task Lembrar_suspende_so_quem_pediu_por_60_minutos_e_ao_fim_ele_e_alertado_e_volta_a_repeticao()
    {
        // CA-10 / ADI-01, ADI-02 (nada aos 59:59; alerta aos 60:00), ADI-03 (volta à repetição normal).
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1, M(1), RotasDeDemandas.LembrarEm1Hora(numero), null); // até 61:00

        var recebidos = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(5, 60), M(60, 59), M(61), M(65)], t1, t2);

        Assert.Equal([(M(61), FimDoLembrar), (M(65), Repeticao)], recebidos[0]);
        Assert.Equal([.. ACadaCinco(5, 60).Select(m => (m, Repeticao)), (M(65), Repeticao)], recebidos[1]);
    }

    [Fact]
    public async Task Lembrar_de_novo_suspende_por_mais_uma_hora()
    {
        // ADI-08: sem limite de vezes.
        var t1 = await ConectarAsync();
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1, M(1), RotasDeDemandas.LembrarEm1Hora(numero), null);
        var primeiraHora = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(5, 60), M(61)], t1);
        await PassoAsync(t1, M(62), RotasDeDemandas.LembrarEm1Hora(numero), null); // até 122:00

        var segundaHora = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(65, 120), M(122), M(125)], t1);

        Assert.Equal([(M(61), FimDoLembrar)], primeiraHora[0]);
        Assert.Equal([(M(122), FimDoLembrar), (M(125), Repeticao)], segundaHora[0]);
    }

    [Fact]
    public async Task Fim_do_lembrar_junto_com_a_repeticao_vira_uma_apresentacao_so()
    {
        // DUP-03. Na mesma verificação: o "Lembrar" termina aos 60:00, junto com a repetição dos 60:00.
        // Em verificações seguidas: termina aos 64:58, e a repetição dos 65:00 sai na verificação seguinte (65:03).
        var t1 = await ConectarAsync();
        var mesmaVerificacao = await CriarAsync(M(0));
        var verificacoesSeguidas = await CriarAsync(M(0));
        await PassoAsync(t1, M(0), RotasDeDemandas.LembrarEm1Hora(mesmaVerificacao), null);
        await PassoAsync(t1, M(4, 58), RotasDeDemandas.LembrarEm1Hora(verificacoesSeguidas), null);
        DateTimeOffset[] roteiro = [.. ACadaCinco(5, 60), M(64, 58), M(65, 3)];

        var noMesmoInstante = await ProcessarNosMinutosAsync(mesmaVerificacao, roteiro, t1);
        // O roteiro já passou: as verificações de "verificacoesSeguidas" foram feitas junto (a verificação processa tudo).
        var seguidas = t1.AlertasDa(verificacoesSeguidas).Where(a => a.Origem != Criacao).Select(a => a.Origem).ToList();

        Assert.Equal([(M(60), Repeticao), (M(65, 3), Repeticao)], noMesmoInstante[0]);
        Assert.Equal([Repeticao], seguidas);
    }

    [Theory]
    [InlineData("outro técnico assume")]  // CA-11 / ADI-04
    [InlineData("recepção cancela")]      // ADI-05
    [InlineData("ele mesmo assume")]      // ADI-06 (pelo painel, durante a hora)
    public async Task Aceite_ou_cancelamento_durante_o_lembrar_nada_chega_ao_fim_da_hora(string caso)
    {
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1, M(1), RotasDeDemandas.LembrarEm1Hora(numero), null);
        _ = caso switch
        {
            "outro técnico assume" => await PassoAsync(t2, M(30), RotasDeDemandas.Assumir(numero), null),
            "recepção cancela" => await PassoAsync(_recepcao, M(30), RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(1)),
            _ => await PassoAsync(t1, M(20), RotasDeDemandas.Assumir(numero), null),
        };

        var recebidos = await ProcessarNosMinutosAsync(numero, [M(60), M(61), M(65)], t1);

        Assert.Empty(recebidos[0]);
        Assert.Equal(0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from alertas_tecnico where demanda_id = $1", numero)); // o "Lembrar" vencido foi descartado
    }

    [Fact]
    public async Task Devolucao_descarta_o_lembrar_alerta_todos_na_hora_e_nada_extra_ao_fim_da_hora()
    {
        // ADI-10 (T4, S13): T1 adia às 10:00, T2 assume às 10:10, a recepção devolve às 10:20.
        var t1 = await ConectarAsync();
        var t2 = await ConectarAsync();
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1, M(0), RotasDeDemandas.LembrarEm1Hora(numero), null);
        await PassoAsync(t2, M(10), RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(_recepcao, M(20), RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(2));
        await ConexaoDeTeste.SincronizarAsync(_fabrica, t1, t2);

        Assert.All(new[] { t1, t2 }, c => Assert.Equal(
            [(Criacao, 1), (OrigensDoAlerta.Devolucao, 3)], c.AlertasDa(numero).Select(a => (a.Origem, a.Versao))));

        // A repetição recomeça a partir da devolução (20, 25, 30...) e o adiamento descartado não gera nada às 60:00.
        var recebidos = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(25, 60), M(61)], t1, t2);
        Assert.All(recebidos, r => Assert.Equal(ACadaCinco(25, 60).Select(m => (m, Repeticao)), r));
    }

    [Fact]
    public async Task Servidor_reiniciado_no_meio_do_lembrar_alerta_uma_vez_so_e_nao_repete_em_dobro()
    {
        // CA-12 / ADI-07 e DUP-06: os horários estão no banco, e cada alerta é marcado como feito antes de sair.
        var tecnico1 = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var tecnico2 = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var t1 = await ConectarComoAsync(tecnico1);
        var t2 = await ConectarComoAsync(tecnico2);
        var numero = await CriarAsync(M(0));
        await PassoAsync(t1.Sessao, M(1), RotasDeDemandas.LembrarEm1Hora(numero), null);
        await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(5, 30)], t1.Conexao, t2.Conexao);

        await ReiniciarServidorAsync();
        t1 = await ConectarComoAsync(tecnico1);
        t2 = await ConectarComoAsync(tecnico2);
        var depois = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(35, 60), M(61), M(61), M(65)], t1.Conexao, t2.Conexao);

        Assert.Equal([(M(61), FimDoLembrar), (M(65), Repeticao)], depois[0]);
        Assert.Equal([.. ACadaCinco(35, 60).Select(m => (m, Repeticao)), (M(65), Repeticao)], depois[1]);
    }

    [Fact]
    public async Task Servidor_parado_por_varias_repeticoes_alerta_uma_vez_e_segue_o_compasso()
    {
        // DUP-06: depois de uma parada longa, um alerta só, e a repetição continua contada a partir da entrada na fila.
        var t1 = await ConectarAsync();
        var numero = await CriarAsync(M(0));

        var recebidos = await ProcessarNosMinutosAsync(numero, [M(23), M(23), M(25)], t1);

        Assert.Equal([(M(23), Repeticao), (M(25), Repeticao)], recebidos[0]);
        Assert.Equal(M(30), await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
    }

    [Fact]
    public async Task Duas_verificacoes_ao_mesmo_tempo_alertam_cada_repeticao_uma_vez_so()
    {
        // RN-47 / DUP-06: ex.: o serviço e uma segunda execução do servidor esquecida, no mesmo banco. Cada repetição
        // é marcada como feita no banco antes de sair, e só uma das verificações consegue marcá-la.
        var t1 = await ConectarAsync();
        for (var rodada = 0; rodada < 5; rodada++)
        {
            var entrada = M(10 * rodada);
            var daRodada = new List<int>();
            for (var i = 0; i < 4; i++)
            {
                daRodada.Add(await CriarAsync(entrada));
            }

            await Task.WhenAll(
                AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, entrada.AddMinutes(5)),
                AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, entrada.AddMinutes(5)));

            // As demandas das rodadas anteriores continuam na fila e repetem de novo: confere-se só as desta rodada.
            await ConexaoDeTeste.SincronizarAsync(_fabrica, t1);
            Assert.All(daRodada, numero => Assert.Single(t1.AlertasDa(numero), a => a.Origem == Repeticao));
        }
    }

    [Fact]
    public async Task Assumir_no_instante_da_repeticao_nunca_deixa_um_alerta_valido_depois_do_aceite()
    {
        // CONC-09: um responsável; uma repetição que cruza com o aceite leva a versão anterior, e o cliente a
        // descarta ao receber a mudança da demanda (versão 2); nunca sai repetição com a versão nova.
        const int Disputas = 20;
        var t1 = await ConectarAsync();
        var observador = await ConectarAsync();
        var token = await t1.Sessao.Cliente.ObterTokenCsrfAsync();
        var numeros = new List<int>();

        for (var disputa = 0; disputa < Disputas; disputa++)
        {
            var entrada = M(10 * disputa);
            var numero = await CriarAsync(entrada);
            numeros.Add(numero);
            _relogio.Agora = entrada.AddMinutes(5); // a repetição vence agora
            var aceite = t1.Sessao.Cliente.PostarAsync(RotasDeDemandas.Assumir(numero), null, token);
            var verificacao = AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, entrada.AddMinutes(5));
            using var resposta = await aceite;
            await verificacao;
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        }

        await ConexaoDeTeste.SincronizarAsync(_fabrica, t1.Conexao, observador.Conexao);
        foreach (var numero in numeros)
        {
            Assert.Equal(t1.Sessao.Usuario.Id, (await DemandasDeTeste.LerAsync(_conexao, numero)).ResponsavelId);
            Assert.Null(await AlertasDeTeste.ProximoAlertaAsync(_conexao, numero));
            Assert.Contains(new DemandaAlteradaDto(numero, 2, "EmAtendimento"), observador.Conexao.AlteracoesDa(numero));
            Assert.All(observador.Conexao.AlertasDa(numero), a => Assert.Equal(1, a.Versao));
        }
    }

    [Fact]
    public async Task Quem_deixou_de_ser_atendente_ativo_para_de_receber_repeticoes_e_o_fim_do_lembrar()
    {
        // ALR-12 e RN-02: desativado, ou administrador que deixou de atender (alterados direto no banco, com a
        // conexão ainda aberta: os destinatários são conferidos a cada alerta).
        var tecnico = await ConectarAsync();
        var administrador = await ConectarAsync(PerfilUsuario.Administrador, atendeDemandas: true);
        var numero = await CriarAsync(M(0));
        await PassoAsync(tecnico, M(1), RotasDeDemandas.LembrarEm1Hora(numero), null);
        var antes = await ProcessarNosMinutosAsync(numero, [M(5)], tecnico, administrador);

        await UsuariosDeTeste.ExecutarAsync(_conexao, "update usuarios set ativo = false where id = $1", tecnico.Sessao.Usuario.Id);
        await UsuariosDeTeste.ExecutarAsync(_conexao, "update usuarios set atende_demandas = false where id = $1", administrador.Sessao.Usuario.Id);
        var depois = await ProcessarNosMinutosAsync(numero, [.. ACadaCinco(10, 60), M(61), M(65)], tecnico, administrador);

        Assert.Equal([(M(5), Repeticao)], antes[1]);
        Assert.All(depois, r => Assert.Empty(r));
    }

    [Fact]
    public async Task Agendador_roda_sozinho_e_entrega_a_repeticao_vencida()
    {
        // O laço do agendador, de verdade (sem chamar a verificação no teste), num servidor com verificação a cada 100 ms.
        var relogio = new RelogioDeTeste(Inicio);
        await using var fabrica = new FabricaApi(_conexao, relogio, agendador: TimeSpan.FromMilliseconds(100));
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(fabrica, _conexao, PerfilUsuario.Recepcao);
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(fabrica, _conexao, PerfilUsuario.Tecnico);
        await using var conexao = await ConexaoDeTeste.AbrirAsync(fabrica, tecnico.Cliente);
        using var criacao = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda("Rede caiu", null, "Ana", "Sala 3"));
        var numero = (await ClienteDaApi.LerAsync<DemandaDto>(criacao)).Numero;

        relogio.Agora = Inicio.AddMinutes(5);
        var limite = DateTime.UtcNow.AddSeconds(10);
        while (!conexao.AlertasDa(numero).Any(a => a.Origem == Repeticao) && DateTime.UtcNow < limite)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        Assert.Single(conexao.AlertasDa(numero), a => a.Origem == Repeticao);
    }

    // ---------- Apoio ----------

    /// <summary>Um horário do roteiro: minutos (e segundos) depois do início do teste.</summary>
    private static DateTimeOffset M(int minutos, int segundos = 0) => Inicio.AddMinutes(minutos).AddSeconds(segundos);

    private static DateTimeOffset[] ACadaCinco(int deMinuto, int ateMinuto) =>
        Enumerable.Range(0, (ateMinuto - deMinuto) / 5 + 1).Select(i => M(deMinuto + 5 * i)).ToArray();

    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarSessaoAsync(PerfilUsuario perfil, bool atendeDemandas)
    {
        var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);
        _sessoes.Add(sessao);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, sessao.Cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    /// <summary>Um atendente novo, com sessão e conexão abertas; <see cref="Atendente"/> guarda as duas.</summary>
    private async Task<Atendente> ConectarAsync(PerfilUsuario perfil = PerfilUsuario.Tecnico, bool atendeDemandas = false)
    {
        var (sessao, conexao) = await ConectarSessaoAsync(perfil, atendeDemandas);
        return new Atendente(sessao, conexao);
    }

    /// <summary>Sessão e conexão de um usuário que já existe (ex.: de novo, depois de reiniciar o servidor).</summary>
    private async Task<(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)> ConectarComoAsync(Usuario usuario)
    {
        var cliente = ClienteDaApi.Criar(_fabrica);
        await cliente.EntrarComSucessoAsync(usuario.Login);
        var sessao = new SessaoDeTeste(usuario, cliente);
        _sessoes.Add(sessao);
        var conexao = await ConexaoDeTeste.AbrirAsync(_fabrica, cliente);
        _conexoes.Add(conexao);
        return (sessao, conexao);
    }

    /// <summary>Para o servidor (as conexões caem) e sobe outro sobre o mesmo banco e o mesmo relógio.</summary>
    private async Task ReiniciarServidorAsync()
    {
        foreach (var conexao in _conexoes)
        {
            await conexao.DisposeAsync();
        }

        _conexoes.Clear();
        await _fabrica.DisposeAsync();
        _fabrica = new FabricaApi(_conexao, _relogio);
    }

    private async Task<int> CriarAsync(DateTimeOffset em)
    {
        _relogio.Agora = em;
        using var resposta = await _recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Sem internet", "Cabo desconectado", "Paulo", "Recepção"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }

    private Task<DemandaDto> PassoAsync(Atendente atendente, DateTimeOffset em, string rota, object? corpo) =>
        PassoAsync(atendente.Sessao, em, rota, corpo);

    private async Task<DemandaDto> PassoAsync(SessaoDeTeste sessao, DateTimeOffset em, string rota, object? corpo)
    {
        _relogio.Agora = em;
        using var resposta = await sessao.Cliente.PostarAsync(rota, corpo);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    /// <summary>
    /// Faz uma verificação do agendador em cada horário e devolve, por conexão, em que horários chegou alerta da
    /// demanda e com qual origem (sem o alerta da criação, que chega antes do roteiro).
    /// </summary>
    private async Task<List<(DateTimeOffset Quando, string Origem)>[]> ProcessarNosMinutosAsync(
        int numero, DateTimeOffset[] horarios, params ConexaoDeTeste[] conexoes)
    {
        var recebidos = conexoes.Select(_ => new List<(DateTimeOffset, string)>()).ToArray();
        await ConexaoDeTeste.SincronizarAsync(_fabrica, conexoes); // o que veio antes do roteiro (ex.: o alerta da criação) já chegou
        foreach (var horario in horarios)
        {
            var antes = conexoes.Select(c => c.AlertasDa(numero).Count).ToArray();
            await AlertasDeTeste.ProcessarAsync(_fabrica, _relogio, horario);
            await ConexaoDeTeste.SincronizarAsync(_fabrica, conexoes);
            for (var i = 0; i < conexoes.Length; i++)
            {
                recebidos[i].AddRange(conexoes[i].AlertasDa(numero).Skip(antes[i]).Select(a => (horario, a.Origem)));
            }
        }

        return recebidos;
    }

    private Task<List<(DateTimeOffset Quando, string Origem)>[]> ProcessarNosMinutosAsync(
        int numero, DateTimeOffset[] horarios, params Atendente[] atendentes) =>
        ProcessarNosMinutosAsync(numero, horarios, atendentes.Select(a => a.Conexao).ToArray());

    /// <summary>Sessão e conexão de um atendente; converte para a conexão, para as conferências.</summary>
    private sealed record Atendente(SessaoDeTeste Sessao, ConexaoDeTeste Conexao)
    {
        public static implicit operator ConexaoDeTeste(Atendente atendente) => atendente.Conexao;

        public IReadOnlyList<AlertaDto> AlertasDa(int numero) => Conexao.AlertasDa(numero);
    }
}
