using System.Buffers.Binary;
using System.Security.Principal;
using System.Text;
using CentralTI.Desktop.Windows;
using Microsoft.Win32;

namespace CentralTI.Desktop.Tests;

/// <summary>
/// Integração com o Windows que dá para testar sem tela: registro (numa chave de teste em HKCU, apagada no fim),
/// instância única e o som gerado. Bandeja, foco do pop-up e o som tocando são verificados à mão.
/// </summary>
public sealed class WindowsTests : IDisposable
{
    private const string Executavel = @"C:\Program Files\Central TI\CentralTI.Desktop.exe";
    private const string ChaveDosTestes = @"Software\CentralTI.Testes";

    private readonly string _raizDeTeste = $@"{ChaveDosTestes}\{Guid.NewGuid():N}";

    private string CaminhoRun => _raizDeTeste + @"\Run";

    private Preferencias Preferencias => new(Registry.CurrentUser, _raizDeTeste + @"\Desktop");

    public void Dispose()
    {
        Registry.CurrentUser.DeleteSubKeyTree(_raizDeTeste, throwOnMissingSubKey: false);
        using (var chave = Registry.CurrentUser.OpenSubKey(ChaveDosTestes))
        {
            if (chave is null || chave.SubKeyCount > 0 || chave.ValueCount > 0)
            {
                return; // outro teste ainda a usa
            }
        }

        Registry.CurrentUser.DeleteSubKey(ChaveDosTestes, throwOnMissingSubKey: false);
    }

    [Fact]
    public void Iniciar_com_o_windows_liga_na_primeira_vez_e_depois_respeita_a_escolha()
    {
        // RN-30 / CA-24 / APP-04 (S9: ligado por padrão; desligado no menu, não inicia).
        var inicio = new InicioComWindows(Registry.CurrentUser, CaminhoRun, Preferencias, Executavel);
        Assert.Null(inicio.Comando);

        inicio.Aplicar();
        Assert.True(inicio.Ligado);
        Assert.Equal($"\"{Executavel}\"", inicio.Comando);

        inicio.Alternar();
        Assert.False(inicio.Ligado);
        Assert.Null(inicio.Comando);

        // O app abre de novo: continua desligado.
        var depois = new InicioComWindows(Registry.CurrentUser, CaminhoRun, Preferencias, Executavel);
        depois.Aplicar();
        Assert.False(depois.Ligado);
        Assert.Null(depois.Comando);

        depois.Alternar();
        Assert.Equal($"\"{Executavel}\"", depois.Comando);
    }

    [Fact]
    public void Iniciar_com_o_windows_acompanha_o_executavel_atual()
    {
        new InicioComWindows(Registry.CurrentUser, CaminhoRun, Preferencias, Executavel).Aplicar();
        var movido = new InicioComWindows(Registry.CurrentUser, CaminhoRun, Preferencias, @"D:\Apps\CentralTI.Desktop.exe");

        movido.Aplicar();

        Assert.Equal("\"D:\\Apps\\CentralTI.Desktop.exe\"", movido.Comando);
    }

    [Fact]
    public void Senha_lembrada_fica_cifrada_no_registro_e_volta_igual()
    {
        // Ajuste de 26/10/2026: "Lembrar a senha" no app. Nunca em texto no registro.
        var senhaLembrada = new SenhaLembrada(Preferencias);
        const string senha = "Senha-çõá-de-teste-123";

        senhaLembrada.Guardar("ana", senha);

        Assert.Equal(("ana", senha), new SenhaLembrada(Preferencias).Ler());
        var noRegistro = Preferencias.SenhaCifrada!;
        Assert.DoesNotContain(senha, System.Text.Encoding.UTF8.GetString(noRegistro), StringComparison.Ordinal);
        Assert.DoesNotContain(senha, System.Text.Encoding.Unicode.GetString(noRegistro), StringComparison.Ordinal);
    }

    [Fact]
    public void Esquecer_apaga_a_senha_e_mantem_o_login()
    {
        var senhaLembrada = new SenhaLembrada(Preferencias);
        senhaLembrada.Guardar("ana", "segredo-123");

        senhaLembrada.Esquecer();

        Assert.Null(senhaLembrada.Ler());
        Assert.Null(Preferencias.SenhaCifrada);
        Assert.Equal("ana", Preferencias.UltimoLogin);
    }

    [Fact]
    public void Senha_guardada_que_nao_abre_e_esquecida()
    {
        // Ex.: o registro copiado de outra conta do Windows, ou dados corrompidos.
        var preferencias = Preferencias;
        preferencias.UltimoLogin = "ana";
        preferencias.SenhaCifrada = [1, 2, 3, 4, 5];

        Assert.Null(new SenhaLembrada(preferencias).Ler());
        Assert.Null(preferencias.SenhaCifrada);
    }

    [Fact]
    public void Preferencias_guardam_o_ultimo_login()
    {
        var preferencias = Preferencias;
        Assert.Null(preferencias.UltimoLogin);
        preferencias.UltimoLogin = "ana";
        Assert.Equal("ana", Preferencias.UltimoLogin);
        preferencias.UltimoLogin = null;
        Assert.Null(Preferencias.UltimoLogin);
    }

    [Fact]
    public async Task Uma_instancia_por_nome_e_a_segunda_execucao_pede_que_a_primeira_apareca()
    {
        // RN-29 / CA-23 / APP-03 / DUP-04. O nome leva o SID do usuário do Windows: outro usuário tem outro nome.
        var nome = $"CentralTI.Testes.{Guid.NewGuid():N}";
        var pedido = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var primeira = InstanciaUnica.Tentar(nome);
        Assert.NotNull(primeira);
        primeira.AoPedirParaMostrar(() => pedido.TrySetResult());

        Assert.Null(InstanciaUnica.Tentar(nome));
        await pedido.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        using var deOutroUsuario = InstanciaUnica.Tentar(nome + ".outro");
        Assert.NotNull(deOutroUsuario);
    }

    [Fact]
    public void Depois_que_a_instancia_termina_outra_pode_abrir()
    {
        var nome = $"CentralTI.Testes.{Guid.NewGuid():N}";
        InstanciaUnica.Tentar(nome)!.Dispose();
        using var nova = InstanciaUnica.Tentar(nome);
        Assert.NotNull(nova);
    }

    [Fact]
    public void O_nome_da_instancia_leva_o_sid_do_usuario_do_windows()
    {
        Assert.Equal($"CentralTI.Desktop.{WindowsIdentity.GetCurrent().User!.Value}", InstanciaUnica.NomeDoUsuarioAtual());
    }

    [Fact]
    public void O_som_e_um_wav_pcm_valido_audivel_e_curto()
    {
        // RN-33: o app toca o próprio som (não depende das notificações do Windows: CA-27).
        var wav = Som.GerarWav();

        Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(wav.Length - 8, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(4)));
        Assert.Equal("WAVEfmt ", Encoding.ASCII.GetString(wav, 8, 8));
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(20))); // PCM
        Assert.Equal(1, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(22))); // mono
        Assert.Equal(Som.AmostrasPorSegundo, BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(24)));
        Assert.Equal(16, BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(34)));
        Assert.Equal("data", Encoding.ASCII.GetString(wav, 36, 4));
        var bytesDeDados = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40));
        Assert.Equal(wav.Length - 44, bytesDeDados);

        var duracao = bytesDeDados / 2.0 / Som.AmostrasPorSegundo;
        Assert.InRange(duracao, 0.5, 1.5);
        var pico = Enumerable.Range(0, bytesDeDados / 2).Max(i => Math.Abs((int)BinaryPrimitives.ReadInt16LittleEndian(wav.AsSpan(44 + (2 * i)))));
        Assert.InRange(pico, short.MaxValue / 3, short.MaxValue);
    }
}
