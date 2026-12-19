using CentralTI.Domain.Regras;

namespace CentralTI.Domain.Tests;

/// <summary>Repetição dos alertas (RN-17) e conteúdo do pop-up (RN-32).</summary>
public class RegrasDeAlertaTests
{
    private static readonly DateTimeOffset Entrada = new(2026, 10, 19, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Cinco = TimeSpan.FromMinutes(5);

    [Theory]
    // prevista (min após a entrada), agora (min), próxima esperada (min)
    [InlineData(5, 5, 10)]     // repetição no horário: a seguinte vem um intervalo depois (CA-07)
    [InlineData(5, 6, 10)]     // processada com atraso: o compasso não muda
    [InlineData(5, 10, 15)]    // atrasou exatamente um intervalo
    [InlineData(5, 23, 25)]    // servidor parado por várias repetições: um alerta só e segue o compasso
    [InlineData(5, 4, 10)]     // nunca volta para trás
    public void Repeticao_conta_a_partir_da_entrada_na_fila(int prevista, int agora, int esperada) =>
        Assert.Equal(Entrada.AddMinutes(esperada),
            RegrasDeAlerta.ProximaRepeticao(Entrada.AddMinutes(prevista), Cinco, Entrada.AddMinutes(agora)));

    [Fact]
    public void Intervalo_precisa_ser_positivo() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => RegrasDeAlerta.ProximaRepeticao(Entrada, TimeSpan.Zero, Entrada));

    [Fact]
    public void Intervalo_vai_de_1_a_60_minutos_com_padrao_5_e_o_lembrar_dura_60_minutos()
    {
        Assert.Equal((1, 60, 5), (RegrasDeAlerta.IntervaloMinimoMinutos, RegrasDeAlerta.IntervaloMaximoMinutos,
            RegrasDeAlerta.IntervaloPadraoMinutos));
        Assert.Equal(TimeSpan.FromMinutes(60), RegrasDeAlerta.DuracaoDoLembrar);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("Impressora não liga", "Impressora não liga")]
    public void Descricao_curta_vai_inteira_e_sem_descricao_fica_nulo(string? descricao, string? esperado) =>
        Assert.Equal(esperado, RegrasDeAlerta.InicioDaDescricao(descricao));

    [Fact]
    public void Descricao_longa_e_cortada_em_140_caracteres_com_reticencias()
    {
        var exata = new string('a', 140);
        Assert.Equal(exata, RegrasDeAlerta.InicioDaDescricao(exata));

        var inicio = RegrasDeAlerta.InicioDaDescricao(new string('b', 141))!;
        Assert.Equal(140, inicio.Length);
        Assert.Equal(new string('b', 139) + "…", inicio);
    }

    [Fact]
    public void Corte_nao_separa_caractere_de_dois_codigos_nem_deixa_espaco_antes_das_reticencias()
    {
        var comEmoji = new string('c', 138) + "😀" + new string('d', 10); // o emoji ocupa as posições 138 e 139
        Assert.Equal(new string('c', 138) + "…", RegrasDeAlerta.InicioDaDescricao(comEmoji));

        var comEspaco = new string('e', 130) + "         " + new string('f', 10);
        Assert.Equal(new string('e', 130) + "…", RegrasDeAlerta.InicioDaDescricao(comEspaco));
    }
}
