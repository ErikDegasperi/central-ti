using Microsoft.Win32;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// "Iniciar com o Windows" (RN-30, CA-24): um valor em HKCU\...\CurrentVersion\Run, só do usuário atual. Ligado por
/// padrão (S9): na primeira vez que o app abre, o valor é criado; depois vale a escolha do menu da bandeja.
/// </summary>
public sealed class InicioComWindows(RegistryKey raiz, string caminhoRun, Preferencias preferencias, string executavel)
{
    public const string CaminhoRunPadrao = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string NomeDoValor = "CentralTI";

    public static InicioComWindows DoUsuarioAtual(Preferencias preferencias, string executavel) =>
        new(Registry.CurrentUser, CaminhoRunPadrao, preferencias, executavel);

    /// <summary>A escolha do usuário; ligado enquanto ele não escolheu nada (S9).</summary>
    public bool Ligado => preferencias.IniciarComWindows ?? true;

    /// <summary>O comando gravado no registro; nulo se o app não inicia com o Windows.</summary>
    public string? Comando
    {
        get
        {
            using var chave = raiz.OpenSubKey(caminhoRun);
            return chave?.GetValue(NomeDoValor) as string;
        }
    }

    /// <summary>Ao abrir o app: grava a escolha (o padrão, na primeira vez) e mantém o caminho do executável atual.</summary>
    public void Aplicar()
    {
        preferencias.IniciarComWindows = Ligado;
        Gravar(Ligado);
    }

    public void Alternar()
    {
        preferencias.IniciarComWindows = !Ligado;
        Gravar(Ligado);
    }

    private void Gravar(bool ligado)
    {
        using var chave = raiz.CreateSubKey(caminhoRun);
        if (ligado)
        {
            chave.SetValue(NomeDoValor, $"\"{executavel}\"", RegistryValueKind.String);
        }
        else
        {
            chave.DeleteValue(NomeDoValor, throwOnMissingValue: false);
        }
    }
}
