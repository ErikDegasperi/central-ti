using Microsoft.Win32;

namespace CentralTI.Desktop.Windows;

/// <summary>Preferências do app de cada usuário do Windows, no registro (por padrão, HKCU\Software\CentralTI\Desktop).</summary>
public sealed class Preferencias(RegistryKey raiz, string caminho)
{
    public const string CaminhoPadrao = @"Software\CentralTI\Desktop";

    public static Preferencias DoUsuarioAtual() => new(Registry.CurrentUser, CaminhoPadrao);

    /// <summary>O último login que entrou neste PC, para já vir preenchido.</summary>
    public string? UltimoLogin
    {
        get => Ler("UltimoLogin") as string;
        set => Gravar("UltimoLogin", value, RegistryValueKind.String);
    }

    /// <summary>
    /// A senha do "Lembrar a senha", já cifrada pelo Windows (<see cref="SenhaLembrada"/>); nunca em texto. Nulo sem a
    /// opção.
    /// </summary>
    public byte[]? SenhaCifrada
    {
        get => Ler("SenhaCifrada") as byte[];
        set => Gravar("SenhaCifrada", value, RegistryValueKind.Binary);
    }

    /// <summary>A escolha do usuário no menu da bandeja; nulo enquanto ele não escolheu nada.</summary>
    public bool? IniciarComWindows
    {
        get => Ler("IniciarComWindows") is int valor ? valor != 0 : null;
        set => Gravar("IniciarComWindows", value is null ? null : value.Value ? 1 : 0, RegistryValueKind.DWord);
    }

    private object? Ler(string nome)
    {
        using var chave = raiz.OpenSubKey(caminho);
        return chave?.GetValue(nome);
    }

    private void Gravar(string nome, object? valor, RegistryValueKind tipo)
    {
        using var chave = raiz.CreateSubKey(caminho);
        if (valor is null)
        {
            chave.DeleteValue(nome, throwOnMissingValue: false);
        }
        else
        {
            chave.SetValue(nome, valor, tipo);
        }
    }
}
