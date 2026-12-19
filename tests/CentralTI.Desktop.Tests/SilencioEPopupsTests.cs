using System.Windows;
using CentralTI.Desktop.Alertas;

namespace CentralTI.Desktop.Tests;

public class SilencioEPopupsTests
{
    private static readonly DateTimeOffset Agora = new(2026, 10, 19, 13, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Silenciar_corta_o_som_por_1_hora_e_ele_volta_sozinho()
    {
        // RN-34 / CA-26 / APP-09.
        var relogio = new RelogioFixo(Agora);
        var silencio = new Silencio(relogio);
        Assert.False(silencio.Ativo);

        silencio.SilenciarPor1Hora();
        Assert.Equal(Agora.AddHours(1), silencio.Ate);

        relogio.Agora = Agora.AddMinutes(59).AddSeconds(59);
        Assert.True(silencio.Ativo);

        relogio.Agora = Agora.AddHours(1);
        Assert.False(silencio.Ativo);
        Assert.Null(silencio.Ate);
    }

    [Fact]
    public void Desligar_o_silencio_religa_o_som_na_hora()
    {
        var silencio = new Silencio(new RelogioFixo(Agora));
        silencio.SilenciarPor1Hora();
        silencio.Desligar();
        Assert.False(silencio.Ativo);
    }

    [Fact]
    public void Pop_ups_numa_fileira_so_no_canto_inferior_direito_com_a_barra_logo_acima()
    {
        // Ajuste de 26/10/2026: uma fileira, o mais antigo embaixo; sem colunas novas pela tela. Área de 1366 × 1000.
        var area = new Rect(0, 0, 1366, 1000);
        var popup = new Size(380, 286);

        Assert.Equal([new Point(974, 702), new Point(974, 404)], PosicoesDosPopups.Calcular(area, popup, 2));
        Assert.Equal(new Point(1054, 352), PosicoesDosPopups.Barra(area, popup, new Size(300, 40), 2));
    }

    [Theory]
    [InlineData(1000, 3)] // 1000 - 40 - 24 = 936 → 3 de 298
    [InlineData(728, 2)]  // barra de tarefas de 40 px numa tela de 768
    [InlineData(620, 1)]  // sem o espaço da barra caberiam 2 (620 - 24 = 596 = 2 × 298)
    [InlineData(200, 1)]  // tela pequena: pelo menos um
    public void Cabem_quantos_a_altura_permite_deixando_a_barra(double altura, int cabem)
    {
        // Os que não cabem esperam a vez (DUP-07: todos aparecem, à medida que os de baixo saem).
        Assert.Equal(cabem, PosicoesDosPopups.Cabem(new Rect(0, 0, 1366, altura), new Size(380, 286), alturaDaBarra: 40));
    }

    [Fact]
    public void Pop_up_maior_que_a_area_fica_dentro_dela()
    {
        var area = new Rect(100, 50, 300, 200);
        Assert.All(PosicoesDosPopups.Calcular(area, new Size(380, 286), 3), p => Assert.Equal(new Point(100, 50), p));
    }

    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = agora;

        public override DateTimeOffset GetUtcNow() => Agora;
    }
}
