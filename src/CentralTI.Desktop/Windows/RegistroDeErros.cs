using System.IO;
using System.Windows;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// Erros inesperados vão para %LOCALAPPDATA%\CentralTI\Desktop\erros.log, e o app continua na bandeja: um app de
/// alertas que fecha sozinho deixa o técnico sem aviso. Nunca grava senhas (as exceções não as contêm).
/// </summary>
public static class RegistroDeErros
{
    public static string Pasta { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CentralTI", "Desktop");

    public static void Instalar(Application aplicativo)
    {
        aplicativo.DispatcherUnhandledException += (_, evento) =>
        {
            Registrar(evento.Exception);
            evento.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, evento) =>
        {
            if (evento.ExceptionObject is Exception erro)
            {
                Registrar(erro);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, evento) =>
        {
            Registrar(evento.Exception);
            evento.SetObserved();
        };
    }

    public static void Registrar(Exception erro)
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            File.AppendAllText(Path.Combine(Pasta, "erros.log"), $"{DateTimeOffset.Now:O} {erro}{Environment.NewLine}");
        }
        catch (Exception falha) when (falha is IOException or UnauthorizedAccessException)
        {
            // sem onde registrar: segue
        }
    }
}
