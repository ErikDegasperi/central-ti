using System.IO;
using System.Media;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// O som do alerta (RN-33), tocado pelo próprio app: não depende das notificações do Windows nem do "Não perturbe"
/// (CA-27), só do volume do PC. É gerado aqui (dois toques, como uma campainha), sem arquivo de som de terceiros.
/// </summary>
public sealed class Som : IDisposable
{
    public const int AmostrasPorSegundo = 22_050;

    private readonly MemoryStream _wav = new(GerarWav());
    private readonly SoundPlayer _tocador;

    public Som()
    {
        _tocador = new SoundPlayer(_wav);
        _tocador.Load();
    }

    /// <summary>Toca sem esperar terminar; um toque novo recomeça o som.</summary>
    public void Tocar() => _tocador.Play();

    public void Dispose()
    {
        _tocador.Dispose();
        _wav.Dispose();
    }

    /// <summary>WAV PCM de 16 bits, mono: duas notas (mi e dó) com harmônico e decaimento, cerca de 0,9 s.</summary>
    public static byte[] GerarWav()
    {
        (double Frequencia, double Inicio, double Duracao)[] notas = [(659.25, 0.0, 0.45), (523.25, 0.32, 0.6)];
        var total = (int)(AmostrasPorSegundo * notas.Max(n => n.Inicio + n.Duracao));
        var amostras = new double[total];
        foreach (var (frequencia, inicio, duracao) in notas)
        {
            var primeira = (int)(inicio * AmostrasPorSegundo);
            var quantidade = (int)(duracao * AmostrasPorSegundo);
            for (var i = 0; i < quantidade && primeira + i < total; i++)
            {
                var t = (double)i / AmostrasPorSegundo;
                var ataque = Math.Min(1, t / 0.005); // sem estalo no início
                var envelope = ataque * Math.Exp(-t * 5.5) * (1 - ((double)i / quantidade)); // termina em zero
                amostras[primeira + i] += envelope
                    * ((0.75 * Math.Sin(2 * Math.PI * frequencia * t)) + (0.25 * Math.Sin(2 * Math.PI * 2 * frequencia * t)));
            }
        }

        using var saida = new MemoryStream();
        using var escritor = new BinaryWriter(saida);
        var bytesDeDados = total * sizeof(short);
        escritor.Write("RIFF"u8);
        escritor.Write(36 + bytesDeDados);
        escritor.Write("WAVE"u8);
        escritor.Write("fmt "u8);
        escritor.Write(16); // tamanho do bloco fmt
        escritor.Write((short)1); // PCM
        escritor.Write((short)1); // mono
        escritor.Write(AmostrasPorSegundo);
        escritor.Write(AmostrasPorSegundo * sizeof(short)); // bytes por segundo
        escritor.Write((short)sizeof(short)); // bytes por amostra
        escritor.Write((short)16); // bits por amostra
        escritor.Write("data"u8);
        escritor.Write(bytesDeDados);
        foreach (var amostra in amostras)
        {
            escritor.Write((short)Math.Round(Math.Clamp(amostra * 0.8, -1, 1) * short.MaxValue));
        }

        escritor.Flush();
        return saida.ToArray();
    }
}
