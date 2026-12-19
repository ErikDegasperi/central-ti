using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace CentralTI.Desktop.Windows;

/// <summary>
/// "Lembrar a senha" (ajuste pedido pelo usuário em 26/10/2026): a senha fica no registro, junto das preferências,
/// cifrada pelo próprio Windows (DPAPI) para o usuário do Windows atual. Só ele, neste PC, consegue abri-la; cópia do
/// registro para outra conta ou outro PC não serve. Quem usar o PC com esta conta do Windows entra como o técnico: é o
/// custo da opção, aceito pelo usuário.
/// </summary>
public sealed partial class SenhaLembrada(Preferencias preferencias)
{
    /// <summary>Separa estes dados de outros que o mesmo usuário do Windows cifre com a DPAPI.</summary>
    private static readonly byte[] Entropia = Encoding.UTF8.GetBytes("CentralTI.Desktop/senha-lembrada/v1");

    private const int SemInterface = 0x1; // CRYPTPROTECT_UI_FORBIDDEN

    /// <summary>O login e a senha guardados, ou nulo. Dados que não abrem mais (outra conta, corrompidos) são apagados.</summary>
    public (string Login, string Senha)? Ler()
    {
        if (preferencias.UltimoLogin is not { Length: > 0 } login || preferencias.SenhaCifrada is not { } cifrada)
        {
            return null;
        }

        try
        {
            return (login, Encoding.UTF8.GetString(Chamar(cifrada, cifrar: false)));
        }
        catch (CryptographicException)
        {
            Esquecer();
            return null;
        }
    }

    public void Guardar(string login, string senha)
    {
        preferencias.UltimoLogin = login;
        preferencias.SenhaCifrada = Chamar(Encoding.UTF8.GetBytes(senha), cifrar: true);
    }

    /// <summary>Ao sair da conta, ao desmarcar a opção, ou quando a senha guardada deixou de valer.</summary>
    public void Esquecer() => preferencias.SenhaCifrada = null;

    private static unsafe byte[] Chamar(byte[] dados, bool cifrar)
    {
        fixed (byte* entrada = dados, extra = Entropia)
        {
            var blobDeEntrada = new Blob { Tamanho = dados.Length, Dados = (nint)entrada };
            var blobDaEntropia = new Blob { Tamanho = Entropia.Length, Dados = (nint)extra };
            var ok = cifrar
                ? CryptProtectData(in blobDeEntrada, 0, in blobDaEntropia, 0, 0, SemInterface, out var saida)
                : CryptUnprotectData(in blobDeEntrada, 0, in blobDaEntropia, 0, 0, SemInterface, out saida);
            if (!ok)
            {
                throw new CryptographicException("O Windows não conseguiu abrir a senha guardada.",
                    new Win32Exception(Marshal.GetLastPInvokeError()));
            }

            try
            {
                var resultado = new byte[saida.Tamanho];
                Marshal.Copy(saida.Dados, resultado, 0, saida.Tamanho);
                return resultado;
            }
            finally
            {
                LocalFree(saida.Dados);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Tamanho;
        public nint Dados;
    }

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptProtectData(
        in Blob entrada, nint descricao, in Blob entropia, nint reservado, nint aviso, int opcoes, out Blob saida);

    [LibraryImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CryptUnprotectData(
        in Blob entrada, nint descricao, in Blob entropia, nint reservado, nint aviso, int opcoes, out Blob saida);

    [LibraryImport("kernel32.dll")]
    private static partial nint LocalFree(nint memoria);
}
