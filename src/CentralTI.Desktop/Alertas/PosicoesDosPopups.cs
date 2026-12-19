using System.Windows;

namespace CentralTI.Desktop.Alertas;

/// <summary>
/// Onde fica cada pop-up: numa fileira só, no canto inferior direito da área de trabalho do monitor principal,
/// empilhados para cima, o mais antigo embaixo (ajuste de 26/10/2026; antes, uma coluna nova à esquerda quando a
/// primeira enchia). Os que não cabem esperam a vez e aparecem à medida que os de baixo saem: todos aparecem, sem se
/// cobrirem (DUP-07). Logo acima da fileira fica a barra dos alertas ("Não pegar todos").
/// </summary>
public static class PosicoesDosPopups
{
    public const double Margem = 12;

    /// <summary>Quantos pop-ups cabem na fileira, deixando o espaço da barra no alto (pelo menos um).</summary>
    public static int Cabem(Rect areaDeTrabalho, Size popup, double alturaDaBarra) =>
        Math.Max(1, (int)((areaDeTrabalho.Height - alturaDaBarra - (2 * Margem)) / (popup.Height + Margem)));

    /// <summary>O canto superior esquerdo de cada um dos <paramref name="visiveis"/> pop-ups, na ordem de abertura.</summary>
    public static IReadOnlyList<Point> Calcular(Rect areaDeTrabalho, Size popup, int visiveis) =>
        Enumerable.Range(0, visiveis)
            .Select(i => DentroDa(areaDeTrabalho, new Point(
                areaDeTrabalho.Right - popup.Width - Margem,
                areaDeTrabalho.Bottom - ((i + 1) * (popup.Height + Margem)))))
            .ToList();

    /// <summary>A barra dos alertas: logo acima do pop-up de cima da fileira, alinhada à direita.</summary>
    public static Point Barra(Rect areaDeTrabalho, Size popup, Size barra, int visiveis) =>
        DentroDa(areaDeTrabalho, new Point(
            areaDeTrabalho.Right - barra.Width - Margem,
            areaDeTrabalho.Bottom - (visiveis * (popup.Height + Margem)) - barra.Height - Margem));

    private static Point DentroDa(Rect area, Point ponto) => new(Math.Max(area.Left, ponto.X), Math.Max(area.Top, ponto.Y));
}
