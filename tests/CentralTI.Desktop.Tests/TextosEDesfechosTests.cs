using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;
using CentralTI.Desktop.Servidor;

namespace CentralTI.Desktop.Tests;

public class TextosEDesfechosTests
{
    private static readonly TimeZoneInfo Brasilia =
        TimeZoneInfo.CreateCustomTimeZone("Teste -03", TimeSpan.FromHours(-3), "Teste -03", "Teste -03");

    [Theory]
    [InlineData(OrigensDoAlerta.Criacao, "Criada em 19/10 às 10:05")]
    [InlineData(OrigensDoAlerta.Devolucao, "Devolvida à fila · criada em 19/10 às 10:05")]
    [InlineData(OrigensDoAlerta.Repeticao, "Ainda aguardando · criada em 19/10 às 10:05")]
    [InlineData(OrigensDoAlerta.FimDoLembrar, "Fim do \"Lembrar em 1 hora\" · criada em 19/10 às 10:05")]
    public void Situacao_diz_por_que_o_alerta_apareceu_e_o_horario_absoluto_de_criacao(string origem, string esperado)
    {
        // RN-32 (horário de criação), RN-07 (horário do servidor, mostrado no fuso do PC).
        Assert.Equal(esperado, TextosDoAlerta.Situacao(Alerta(origem), Brasilia));
    }

    [Fact]
    public void Textos_da_demanda_vao_como_vieram()
    {
        // CA-05 / SEG-04 / RN-06: nada é interpretado; o pop-up usa TextBlock.Text, que mostra o texto puro.
        var alerta = Alerta(OrigensDoAlerta.Criacao) with { Solicitante = "<b>Maria</b>", Empresa = "<script>x</script>" };
        Assert.Equal("Solicitante: <b>Maria</b>", TextosDoAlerta.Solicitante(alerta));
        Assert.Equal("Empresa: <script>x</script>", TextosDoAlerta.Empresa(alerta));
        Assert.Equal("NOVA DEMANDA", TextosDoAlerta.Cabecalho);
        Assert.Equal("Local: <i>Sala</i> · Contato: <u>214</u>",
            TextosDoAlerta.LocalEContato(alerta with { Local = "<i>Sala</i>", Contato = "<u>214</u>" }));
        Assert.Equal("#1234", TextosDoAlerta.Numero(1234));
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("Sala 3, 2º andar", null, "Local: Sala 3, 2º andar")]
    [InlineData(null, "ramal 214", "Contato: ramal 214")]
    [InlineData("Sala 3", "ramal 214", "Local: Sala 3 · Contato: ramal 214")]
    [InlineData("  ", "", null)]
    public void Local_e_contato_numa_linha_que_some_sem_nenhum_dos_dois(string? local, string? contato, string? esperado) =>
        Assert.Equal(esperado, TextosDoAlerta.LocalEContato(Alerta(OrigensDoAlerta.Criacao) with { Local = local, Contato = contato }));

    [Theory]
    [InlineData(2, 0, "2 alertas abertos", null)]
    [InlineData(5, 2, "5 alertas abertos", "2 esperando espaço na tela")]
    [InlineData(1, 0, "1 alerta aberto", null)]
    public void A_barra_conta_os_alertas_abertos_e_os_que_esperam_espaco(int abertos, int naEspera, string esperado, string? espera)
    {
        // Ajuste de 26/10/2026: a fileira e o "Não pegar todos" (duas linhas, para caber ao lado do botão).
        Assert.Equal((esperado, espera), (TextosDoAlerta.Abertos(abertos), TextosDoAlerta.NaEspera(naEspera)));
    }

    [Fact]
    public void Assumir_aceito_mostra_a_confirmacao_e_fecha_depois_as_respostas_fecham_na_hora()
    {
        Assert.Equal(new DesfechoDaAcao("Você assumiu a demanda #7.", FimDoPopup.FecharDepoisDaMensagem, Aceita: true),
            DesfechoDaAcao.Sucesso(AcaoDoAlerta.Assumir, 7));
        Assert.All([AcaoDoAlerta.NaoPegar, AcaoDoAlerta.LembrarEm1Hora],
            acao => Assert.Equal(new DesfechoDaAcao(null, FimDoPopup.FecharJa, Aceita: true), DesfechoDaAcao.Sucesso(acao, 7)));
    }

    [Theory]
    [InlineData(409, "Esta demanda já foi assumida por Ana.", FimDoPopup.FecharDepoisDaMensagem)]
    [InlineData(404, "Demanda não encontrada.", FimDoPopup.FecharDepoisDaMensagem)]
    [InlineData(403, "Sem permissão para esta ação.", FimDoPopup.FecharDepoisDaMensagem)]
    [InlineData(400, "Token anti-CSRF ausente ou inválido.", FimDoPopup.ManterAberto)]
    [InlineData(500, "O servidor não conseguiu atender ao pedido (código 500).", FimDoPopup.ManterAberto)]
    public void Recusa_mostra_o_motivo_do_servidor(int status, string mensagem, FimDoPopup fim)
    {
        // RN-22 e RN-26: o motivo vem do servidor. Recusa pelo estado ou pela permissão fecha; as outras deixam tentar de novo.
        var desfecho = DesfechoDaAcao.Recusa(new ErroDaApi(status, mensagem, new Dictionary<string, string[]>()));
        Assert.Equal(new DesfechoDaAcao(mensagem, fim), desfecho);
    }

    [Fact]
    public void Sessao_encerrada_fecha_e_volta_ao_login()
    {
        var desfecho = DesfechoDaAcao.Recusa(new ErroDaApi(401, "Sessão ausente ou expirada.", new Dictionary<string, string[]>()));
        Assert.Equal(new DesfechoDaAcao(DesfechoDaAcao.SessaoTerminou, FimDoPopup.FecharJa), desfecho);
    }

    [Theory]
    [InlineData("AguardandoAtendimento", null, "A ação não chegou a ser registrada. Tente de novo.", FimDoPopup.ManterAberto)]
    [InlineData("EmAtendimento", "Bruna", "Esta demanda já foi assumida por Bruna.", FimDoPopup.FecharDepoisDaMensagem)]
    [InlineData("Concluida", "Bruna", "Esta demanda não está mais disponível.", FimDoPopup.FecharDepoisDaMensagem)]
    [InlineData("Cancelada", null, "Esta demanda não está mais disponível.", FimDoPopup.FecharDepoisDaMensagem)]
    public void Acao_sem_resposta_que_nao_foi_registrada_depende_de_como_a_demanda_esta(
        string status, string? responsavel, string mensagem, FimDoPopup fim)
    {
        // RN-48 / CA-29: o resultado real, consultado; ainda aguardando, o técnico pode tentar de novo.
        var demanda = new DemandaDto(12, "Impressora", null, "Maria", "Financeiro", status, new UsuarioResumoDto(1, "Recepção"),
            DateTimeOffset.UnixEpoch, responsavel is null ? null : new UsuarioResumoDto(2, responsavel), null, null, null, 2);
        Assert.Equal(new DesfechoDaAcao(mensagem, fim), DesfechoDaAcao.NaoRegistradaComADemanda(demanda));
    }

    [Fact]
    public void Resumo_conta_a_fila_e_as_do_tecnico_e_diz_se_e_reconexao()
    {
        // RN-45 / CA-28: "2 aguardando atendimento; 0 com você".
        static DemandaDto Demanda(int numero, int? responsavel) => new(numero, "D", null, "M", "S",
            responsavel is null ? "AguardandoAtendimento" : "EmAtendimento", new UsuarioResumoDto(1, "R"), DateTimeOffset.UnixEpoch,
            responsavel is null ? null : new UsuarioResumoDto(responsavel.Value, "T"), null, null, null, 1);
        var fila = new FilaDto([Demanda(1, null), Demanda(2, null)], [Demanda(3, 7), Demanda(4, 8), Demanda(5, 7)]);
        var em = new DateTimeOffset(2026, 10, 19, 17, 32, 0, TimeSpan.Zero);

        var resumo = ResumoDaConexao.De(fila, usuarioId: 7, reconexao: true, em);

        Assert.Equal((2, 2), (resumo.Aguardando, resumo.ComVoce));
        Assert.Equal("2 aguardando atendimento · 2 com você", resumo.Texto);
        Assert.Equal("Conexão restabelecida", resumo.Titulo);
        Assert.Equal("Situação às 14:32", resumo.Horario(Brasilia));
        Assert.Equal("Conectado", (resumo with { Reconexao = false }).Titulo);
    }

    private static AlertaDto Alerta(string origem) =>
        new(Guid.NewGuid(), origem, 12, 1, "Impressora parada", "Maria", "Financeiro",
            new DateTimeOffset(2026, 10, 19, 13, 5, 0, TimeSpan.Zero), null);
}
