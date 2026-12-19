using CentralTI.Contracts.TempoReal;
using CentralTI.Desktop.Alertas;

namespace CentralTI.Desktop.Tests;

public class CentralDeAlertasTests
{
    private readonly CentralDeAlertas _central = new();

    [Fact]
    public void Apresenta_cada_identificador_uma_vez_so_mesmo_depois_de_fechado()
    {
        // RN-47, CA-30, DUP-01: o mesmo evento chegando de novo não abre segundo pop-up nem toca de novo.
        var alerta = Alerta(1);
        Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(alerta));
        Assert.Equal(DecisaoDoAlerta.Ignorar, _central.Receber(alerta));

        _central.Fechado(1);
        Assert.Equal(DecisaoDoAlerta.Ignorar, _central.Receber(alerta));
    }

    [Fact]
    public void Um_pop_up_por_demanda_a_repeticao_traz_o_aberto_para_a_frente()
    {
        // RN-24, ALR-03, CA-07 ("no mesmo pop-up, se ainda estiver aberto").
        Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(Alerta(1)));
        Assert.Equal(DecisaoDoAlerta.TrazerParaFrente, _central.Receber(Alerta(1, OrigensDoAlerta.Repeticao)));
        Assert.Equal([1], _central.Abertos);
    }

    [Theory]
    [InlineData(OrigensDoAlerta.Criacao)]
    [InlineData(OrigensDoAlerta.Devolucao)]
    [InlineData(OrigensDoAlerta.Repeticao)]
    [InlineData(OrigensDoAlerta.FimDoLembrar)]
    public void O_app_mostra_todas_as_origens(string origem)
    {
        // RN-33 (som no alerta novo, na repetição e no fim do "Lembrar"); o painel web só mostra criação e devolução.
        Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(Alerta(1, origem)));
    }

    [Fact]
    public void Cinco_demandas_cinco_pop_ups_distintos()
    {
        // DUP-07.
        Assert.All(Enumerable.Range(1, 5), numero => Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(Alerta(numero))));
        Assert.Equal([1, 2, 3, 4, 5], _central.Abertos.Order());
    }

    [Theory]
    [InlineData("EmAtendimento")]
    [InlineData("Cancelada")]
    [InlineData("Concluida")]
    public void Fecha_o_pop_up_quando_a_demanda_sai_da_fila(string status)
    {
        // RN-23, CA-13, CA-19.
        _central.Receber(Alerta(1));
        _central.Receber(Alerta(2));

        Assert.True(_central.DemandaAlterada(new DemandaAlteradaDto(1, 2, status)));
        Assert.Equal([2], _central.Abertos);
        Assert.False(_central.DemandaAlterada(new DemandaAlteradaDto(1, 3, status))); // já estava fechado
    }

    [Fact]
    public void A_mudanca_para_aguardando_nao_fecha_o_pop_up()
    {
        // A própria criação, ou a devolução, avisam a mudança com "Aguardando".
        _central.Receber(Alerta(1));
        Assert.False(_central.DemandaAlterada(new DemandaAlteradaDto(1, 1, CentralDeAlertas.Aguardando)));
        Assert.Equal([1], _central.Abertos);
    }

    [Fact]
    public void A_resposta_dada_em_outro_pc_fecha_o_pop_up()
    {
        // RN-50, DUP-05.
        _central.Receber(Alerta(1));
        Assert.True(_central.AlertaRespondido(1));
        Assert.Empty(_central.Abertos);
        Assert.False(_central.AlertaRespondido(1));
    }

    [Fact]
    public void Descarta_o_alerta_mais_antigo_que_a_ultima_mudanca_da_demanda()
    {
        // CONC-09: uma repetição que cruzou com o aceite chega depois dele, com a versão antiga.
        _central.DemandaAlterada(new DemandaAlteradaDto(1, 2, "EmAtendimento"));
        Assert.Equal(DecisaoDoAlerta.Ignorar, _central.Receber(Alerta(1, OrigensDoAlerta.Repeticao, versao: 1)));
        Assert.Empty(_central.Abertos);

        // Devolvida à fila: a versão 3 é mais nova e aparece.
        Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(Alerta(1, OrigensDoAlerta.Devolucao, versao: 3)));
    }

    [Fact]
    public void Uma_mudanca_antiga_que_chega_depois_nao_faz_a_versao_voltar()
    {
        _central.DemandaAlterada(new DemandaAlteradaDto(1, 4, "EmAtendimento"));
        _central.DemandaAlterada(new DemandaAlteradaDto(1, 2, "EmAtendimento"));
        Assert.Equal(DecisaoDoAlerta.Ignorar, _central.Receber(Alerta(1, versao: 3)));
    }

    [Fact]
    public void Depois_de_fechado_a_proxima_repeticao_abre_o_pop_up_de_novo()
    {
        // CA-08 / RN-18: "Não pegar" fecha o pop-up, e o técnico continua recebendo as repetições.
        _central.Receber(Alerta(1));
        _central.Fechado(1);
        Assert.Equal(DecisaoDoAlerta.Abrir, _central.Receber(Alerta(1, OrigensDoAlerta.Repeticao)));
    }

    [Fact]
    public void Na_reconexao_fecha_so_os_pop_ups_das_demandas_que_sairam_da_fila()
    {
        // RN-46 / REC-03: #1 foi assumida durante a queda; #2 continua aguardando.
        _central.Receber(Alerta(1));
        _central.Receber(Alerta(2));
        var marca = _central.MarcarConsulta();

        Assert.Equal([1], _central.FecharForaDaFila(marca, new HashSet<int> { 2, 9 }));
        Assert.Equal([2], _central.Abertos);
    }

    [Fact]
    public void Na_reconexao_nao_fecha_o_pop_up_de_alerta_que_chegou_depois_da_consulta()
    {
        // A demanda #3 entrou na fila (ou voltou) depois que a consulta começou: a fila consultada é mais velha.
        _central.Receber(Alerta(1));
        var marca = _central.MarcarConsulta();
        _central.Receber(Alerta(3));
        _central.Receber(Alerta(1, OrigensDoAlerta.Devolucao, versao: 3));

        Assert.Empty(_central.FecharForaDaFila(marca, new HashSet<int>()));
        Assert.Equal([1, 3], _central.Abertos.Order());
    }

    private static AlertaDto Alerta(int numero, string origem = OrigensDoAlerta.Criacao, int versao = 1) =>
        new(Guid.NewGuid(), origem, numero, versao, $"Demanda {numero}", "Maria", "Financeiro",
            new DateTimeOffset(2026, 10, 19, 13, 0, 0, TimeSpan.Zero), null);
}
