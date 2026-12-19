using System.ComponentModel;
using System.Diagnostics;

namespace CentralTI.Desktop.Windows;

/// <summary>Abre um endereço do painel no navegador padrão (RN-35).</summary>
public static class Navegador
{
    public static void Abrir(Uri endereco)
    {
        // Só o endereço do próprio servidor, montado pelo app (ConfiguracaoDoApp): nada vindo do texto de uma demanda.
        if (endereco.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("Só endereços https.", nameof(endereco));
        }

        try
        {
            Process.Start(new ProcessStartInfo(endereco.AbsoluteUri) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception erro)
        {
            RegistroDeErros.Registrar(erro); // sem navegador padrão configurado
        }
    }
}
