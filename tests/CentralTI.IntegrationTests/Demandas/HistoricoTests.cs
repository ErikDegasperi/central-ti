using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.Usuarios;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// Linha do tempo da demanda (RN-42; WEB-04 do lado do servidor), pela API real, com PostgreSQL real e o relógio
/// do servidor controlado pelo teste.
/// </summary>
public sealed class HistoricoTests(BancoDeTestes banco) : IAsyncLifetime
{
    // Segundos inteiros (o PostgreSQL guarda microssegundos) e perto do horário real: outros serviços do
    // ASP.NET, como a sessão, também podem ler o relógio do servidor.
    private static readonly DateTimeOffset Inicio =
        new(DateTimeOffset.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, TimeSpan.Zero);

    private readonly RelogioDeTeste _relogio = new(Inicio);
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao, _relogio);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Ciclo_completo_aparece_na_linha_do_tempo_com_autor_perfil_horario_do_servidor_estados_e_dados()
    {
        // SEG-07 / CA-32 completo: criar → Não pegar → Lembrar em 1 hora → assumir → devolver → assumir → concluir
        // (RN-52, RN-54). Quem conclui é a recepção: o evento registra quem executou, e o responsável fica nos dados.
        // Quem consulta é um técnico (S18).
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao, "Rita Recepção");
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico, "Tiago Técnico");
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador, "Ana Administradora", atendeDemandas: true);

        var numero = await CriarAsync(recepcao, Inicio);
        await PassoAsync(tecnico, Inicio.AddMinutes(1), RotasDeDemandas.NaoPegar(numero), null);
        await PassoAsync(tecnico, Inicio.AddMinutes(2), RotasDeDemandas.LembrarEm1Hora(numero), null);
        await PassoAsync(tecnico, Inicio.AddMinutes(3), RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(recepcao, Inicio.AddMinutes(4), RotasDeDemandas.Devolver(numero),
            new PedidoDeDevolucao(2, "Técnico chamado para outra urgência"));
        await PassoAsync(administrador, Inicio.AddMinutes(5), RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(recepcao, Inicio.AddMinutes(6), RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(4));

        var linha = await LinhaDoTempoAsync(tecnico, numero);

        const string Aguardando = "AguardandoAtendimento";
        Assert.Equal(
            [
                new EventoDaDemandaDto(0, "CRIACAO", Inicio, Autor(recepcao),
                    null, Aguardando, null, null, null),
                new EventoDaDemandaDto(0, "NAO_PEGAR", Inicio.AddMinutes(1), Autor(tecnico),
                    Aguardando, Aguardando, null, null, null),
                new EventoDaDemandaDto(0, "LEMBRAR_1H", Inicio.AddMinutes(2), Autor(tecnico),
                    Aguardando, Aguardando, null, null, null, LembrarAte: Inicio.AddMinutes(62)),
                new EventoDaDemandaDto(0, "ACEITE", Inicio.AddMinutes(3), Autor(tecnico),
                    Aguardando, "EmAtendimento", null, null, null),
                new EventoDaDemandaDto(0, "DEVOLUCAO", Inicio.AddMinutes(4), Autor(recepcao),
                    "EmAtendimento", Aguardando, "Técnico chamado para outra urgência", Resumo(tecnico), null),
                new EventoDaDemandaDto(0, "ACEITE", Inicio.AddMinutes(5), Autor(administrador),
                    Aguardando, "EmAtendimento", null, null, null),
                new EventoDaDemandaDto(0, "CONCLUSAO", Inicio.AddMinutes(6), Autor(recepcao),
                    "EmAtendimento", "Concluida", null, null, Resumo(administrador)),
            ],
            linha.Select(e => e with { Id = 0 }));

        // Exatamente os eventos gravados desta demanda, nem mais nem menos (os logins e as outras demandas ficam de fora).
        Assert.Equal((await DemandasDeTeste.EventosAsync(_conexao, numero)).Select(e => e.Id), linha.Select(e => e.Id));
    }

    [Fact]
    public async Task Cancelamento_mostra_quem_cancelou_o_motivo_como_foi_digitado_e_o_responsavel_que_havia()
    {
        // T5, RN-52; SEG-04 do lado do servidor: o texto volta literalmente, sem interpretar HTML.
        const string Motivo = "<script>alert('x')</script> & <b>duplicada</b>";
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador);

        var numero = await CriarAsync(recepcao, Inicio);
        await PassoAsync(tecnico, Inicio.AddMinutes(1), RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(administrador, Inicio.AddMinutes(2), RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(2, Motivo));

        var cancelamento = (await LinhaDoTempoAsync(recepcao, numero))[^1];
        Assert.Equal(
            new EventoDaDemandaDto(cancelamento.Id, "CANCELAMENTO", Inicio.AddMinutes(2), Autor(administrador),
                "EmAtendimento", "Cancelada", Motivo, null, Resumo(tecnico)),
            cancelamento);
    }

    [Fact]
    public async Task Autor_e_tecnico_anterior_aparecem_com_o_nome_e_o_perfil_do_momento_da_acao()
    {
        // RN-54: mudar o cadastro depois não reescreve o histórico; a demanda mostra o nome atual.
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico, "Nome Antigo");
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador);
        var numero = await CriarAsync(recepcao, Inicio);
        await PassoAsync(tecnico, Inicio.AddMinutes(1), RotasDeDemandas.Assumir(numero), null);

        using var alteracao = await administrador.Cliente.PutAsync(RotasDeUsuarios.Usuario(tecnico.Usuario.Id),
            new PedidoDeAlteracaoDeUsuario("Nome Novo", tecnico.Usuario.Login, "Recepcao", AtendeDemandas: false));
        alteracao.EnsureSuccessStatusCode();
        Assert.Equal("Nome Novo", (await DemandasDeTeste.ConsultarAsync(recepcao.Cliente, numero)).Responsavel?.Nome);
        await PassoAsync(recepcao, Inicio.AddMinutes(2), RotasDeDemandas.Devolver(numero), new PedidoDeDevolucao(2));

        var linha = await LinhaDoTempoAsync(recepcao, numero);
        Assert.Equal(["CRIACAO", "ACEITE", "DEVOLUCAO"], linha.Select(e => e.Tipo)); // a alteração do cadastro não é desta demanda
        Assert.Equal(new AutorDoEventoDto(tecnico.Usuario.Id, "Nome Antigo", "Tecnico"), linha[1].Autor);
        Assert.Equal(new UsuarioResumoDto(tecnico.Usuario.Id, "Nome Novo"), linha[2].TecnicoAnterior); // o nome na hora da devolução
    }

    [Fact]
    public async Task Horario_dos_eventos_e_o_do_servidor_mesmo_com_o_relogio_do_cliente_errado()
    {
        // SEG-09, RN-07: o cliente não informa o horário, e o servidor ignora até o cabeçalho Date do pedido.
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        recepcao.Cliente.Http.DefaultRequestHeaders.Date = new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var horarioDoServidor = Inicio.AddHours(3);

        var numero = await CriarAsync(recepcao, horarioDoServidor);

        Assert.Equal(horarioDoServidor, Assert.Single(await LinhaDoTempoAsync(recepcao, numero)).OcorridoEm);
        Assert.Equal(horarioDoServidor, (await DemandasDeTeste.ConsultarAsync(recepcao.Cliente, numero)).CriadaEm);
    }

    [Fact]
    public async Task Linha_do_tempo_segue_a_ordem_dos_fatos_mesmo_se_o_relogio_do_servidor_voltar()
    {
        // Ex.: o relógio do servidor é acertado para trás entre duas ações. Os dois últimos passos têm o mesmo horário.
        using var recepcao = await EntrarComoAsync(PerfilUsuario.Recepcao);
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);

        var numero = await CriarAsync(recepcao, Inicio.AddMinutes(30));
        await PassoAsync(tecnico, Inicio.AddMinutes(10), RotasDeDemandas.Assumir(numero), null);
        await PassoAsync(recepcao, Inicio.AddMinutes(10), RotasDeDemandas.Cancelar(numero), new PedidoDeCancelamento(2));

        var linha = await LinhaDoTempoAsync(recepcao, numero);
        Assert.Equal(
            [("CRIACAO", Inicio.AddMinutes(30)), ("ACEITE", Inicio.AddMinutes(10)), ("CANCELAMENTO", Inicio.AddMinutes(10))],
            linha.Select(e => (e.Tipo, e.OcorridoEm)));
    }

    [Fact]
    public async Task Demanda_inexistente_responde_404_demanda_sem_eventos_responde_lista_vazia_e_sem_sessao_401()
    {
        using var tecnico = await EntrarComoAsync(PerfilUsuario.Tecnico);
        var semEventos = await DemandasDeTeste.CriarAsync(_conexao, tecnico.Usuario.Id); // gravada direto no banco

        using var inexistente = await tecnico.Cliente.GetAsync(RotasDeDemandas.Historico(int.MaxValue));
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal("Demanda não encontrada.", await DemandasDeTeste.MensagemAsync(inexistente));
        Assert.Empty(await LinhaDoTempoAsync(tecnico, semEventos));

        using var anonimo = ClienteDaApi.Criar(_fabrica);
        using var semSessao = await anonimo.GetAsync(RotasDeDemandas.Historico(semEventos));
        Assert.Equal(HttpStatusCode.Unauthorized, semSessao.StatusCode);
    }

    [Fact]
    public async Task Nao_ha_como_alterar_nem_apagar_eventos_pela_API()
    {
        // SEG-08 do lado da API. O lado do banco (UPDATE, DELETE e TRUNCATE recusados com o usuário da aplicação)
        // está em RestricoesDoBancoTests.
        using var administrador = await EntrarComoAsync(PerfilUsuario.Administrador, atendeDemandas: true);
        var numero = await CriarAsync(administrador, Inicio);
        await PassoAsync(administrador, Inicio.AddMinutes(1), RotasDeDemandas.Assumir(numero), null);
        var antes = await LinhaDoTempoAsync(administrador, numero);
        var rotaDoEvento = $"{RotasDeDemandas.Historico(numero)}/{antes[0].Id}";

        foreach (var metodo in new[] { HttpMethod.Post, HttpMethod.Put, HttpMethod.Patch, HttpMethod.Delete })
        {
            using var naLista = await administrador.Cliente.EnviarAsync(metodo, RotasDeDemandas.Historico(numero), new { tipo = "ACEITE" });
            using var noEvento = await administrador.Cliente.EnviarAsync(metodo, rotaDoEvento, new { motivo = "alterado" });
            Assert.Equal((HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound), (naLista.StatusCode, noEvento.StatusCode));
        }

        Assert.Equal(antes, await LinhaDoTempoAsync(administrador, numero));
    }

    // ---------- Apoio ----------

    private Task<SessaoDeTeste> EntrarComoAsync(PerfilUsuario perfil, string? nome = null, bool atendeDemandas = false) =>
        ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas, nome);

    /// <summary>Cria a demanda pela API, com o relógio do servidor no horário indicado.</summary>
    private async Task<int> CriarAsync(SessaoDeTeste sessao, DateTimeOffset horario)
    {
        _relogio.Agora = horario;
        using var resposta = await sessao.Cliente.PostarAsync(
            RotasDeDemandas.Base, new PedidoDeNovaDemanda("Impressora parada", null, "Maria", "Financeiro"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }

    /// <summary>Uma ação que precisa dar certo, com o relógio do servidor no horário indicado.</summary>
    private async Task PassoAsync(SessaoDeTeste sessao, DateTimeOffset horario, string rota, object? corpo)
    {
        _relogio.Agora = horario;
        using var resposta = await sessao.Cliente.PostarAsync(rota, corpo);
        await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    private static async Task<List<EventoDaDemandaDto>> LinhaDoTempoAsync(SessaoDeTeste sessao, int numero)
    {
        using var resposta = await sessao.Cliente.GetAsync(RotasDeDemandas.Historico(numero));
        return await ClienteDaApi.LerAsync<List<EventoDaDemandaDto>>(resposta);
    }

    private static AutorDoEventoDto Autor(SessaoDeTeste sessao) =>
        new(sessao.Usuario.Id, sessao.Usuario.Nome, sessao.Usuario.Perfil.ToString());

    private static UsuarioResumoDto Resumo(SessaoDeTeste sessao) => new(sessao.Usuario.Id, sessao.Usuario.Nome);
}
