using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Drawing.Color;

namespace CentralTI.Desktop.Windows;

public enum SituacaoDoIcone
{
    /// <summary>Conectado: recebe os alertas.</summary>
    Conectado,

    /// <summary>Com sessão, mas sem conexão (tentando reconectar): os alertas não chegam.</summary>
    SemConexao,

    /// <summary>Ninguém entrou.</summary>
    SemSessao,
}

/// <summary>
/// Os ícones do app, desenhados aqui (símbolo próprio, nas cores do painel): azul conectado; cinza com um ponto
/// vermelho sem conexão (RN-37); cinza sem sessão.
/// </summary>
public static partial class Icones
{
    private static readonly Color Azul = Color.FromArgb(0x1F, 0x5F, 0xBF);
    private static readonly Color Cinza = Color.FromArgb(0x8A, 0x94, 0xA3);
    private static readonly Color Vermelho = Color.FromArgb(0xB4, 0x23, 0x18);

    public static Icon Criar(SituacaoDoIcone situacao)
    {
        using var imagem = Desenhar(situacao, 32);
        var alca = imagem.GetHicon();
        try
        {
            using var temporario = Icon.FromHandle(alca);
            return (Icon)temporario.Clone();
        }
        finally
        {
            DestroyIcon(alca);
        }
    }

    /// <summary>O ícone das janelas.</summary>
    public static ImageSource ParaJanela()
    {
        using var icone = Criar(SituacaoDoIcone.Conectado);
        var imagem = Imaging.CreateBitmapSourceFromHIcon(icone.Handle, System.Windows.Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        imagem.Freeze();
        return imagem;
    }

    private static Bitmap Desenhar(SituacaoDoIcone situacao, int tamanho)
    {
        var imagem = new Bitmap(tamanho, tamanho);
        using var grafico = Graphics.FromImage(imagem);
        grafico.SmoothingMode = SmoothingMode.AntiAlias;
        grafico.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        grafico.Clear(Color.Transparent);

        using var fundo = new SolidBrush(situacao == SituacaoDoIcone.Conectado ? Azul : Cinza);
        grafico.FillEllipse(fundo, 1, 1, tamanho - 2, tamanho - 2);

        using var fonte = new Font("Segoe UI", tamanho * 0.44f, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel);
        using var formato = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        grafico.DrawString("TI", fonte, System.Drawing.Brushes.White, new RectangleF(0, 1, tamanho, tamanho), formato);

        if (situacao == SituacaoDoIcone.SemConexao)
        {
            var diametro = tamanho * 0.42f;
            var inicio = tamanho - diametro - 1;
            using var ponto = new SolidBrush(Vermelho);
            using var borda = new System.Drawing.Pen(Color.White, 2);
            grafico.FillEllipse(ponto, inicio, inicio, diametro, diametro);
            grafico.DrawEllipse(borda, inicio, inicio, diametro, diametro);
        }

        return imagem;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(nint alca);
}
