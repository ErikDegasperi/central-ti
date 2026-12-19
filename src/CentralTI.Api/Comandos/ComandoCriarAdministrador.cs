using System.Text;
using CentralTI.Application.Comum;
using CentralTI.Application.Historico;
using CentralTI.Application.Usuarios;
using CentralTI.Domain.Entidades;

namespace CentralTI.Api.Comandos;

/// <summary>
/// Comando de implantação <c>criar-administrador</c>: cria um usuário Administrador pela linha de comando
/// do servidor (é assim que se cria o primeiro acesso) e encerra, sem subir o servidor web.
/// <code>
/// dotnet run --project src/CentralTI.Api -- criar-administrador     (desenvolvimento)
/// CentralTI.Api.exe criar-administrador                              (servidor)
/// </code>
/// Pede nome, login e senha (digitada sem eco). Com a entrada redirecionada, lê uma linha por campo, na mesma
/// ordem (nome, login, senha, confirmação), para que a senha nunca precise ir na linha de comando.
/// O evento USUARIO_CRIADO fica no histórico com o autor "Sistema".
/// </summary>
public static class ComandoCriarAdministrador
{
    public const string Nome = "criar-administrador";

    private const char MarcaDeOrdemDeBytes = '﻿';

    public static async Task<int> ExecutarAsync(
        IServiceProvider servicos, TextReader entrada, TextWriter saida, bool entradaInterativa, CancellationToken cancelamento)
    {
        saida.WriteLine("Central TI - criar administrador");
        var nome = Perguntar("Nome: ");
        var login = Perguntar("Login: ");
        var senha = PerguntarSenha($"Senha (mínimo {Usuario.TamanhoMinimoSenha} caracteres): ");
        var confirmacao = PerguntarSenha("Confirme a senha: ");

        if (!string.Equals(senha, confirmacao, StringComparison.Ordinal))
        {
            saida.WriteLine("As senhas não conferem. Nada foi gravado.");
            return 1;
        }

        await using var escopo = servicos.CreateAsyncScope();
        var cadastro = escopo.ServiceProvider.GetRequiredService<ServicoDeUsuarios>();
        var resultado = await cadastro.CriarAsync(
            new NovoUsuario(nome, login, senha, PerfilUsuario.Administrador, AtendeDemandas: false),
            Autor.Sistema,
            cancelamento);

        if (resultado is Resultado<Usuario>.Sucesso { Valor: var usuario })
        {
            saida.WriteLine($"Administrador \"{usuario.Login}\" criado (id {usuario.Id}).");
            return 0;
        }

        saida.WriteLine("Nada foi gravado:");
        var mensagens = resultado is Resultado<Usuario>.Invalido invalido
            ? invalido.Erros.Values.SelectMany(m => m)
            : [resultado.ToString()];
        foreach (var mensagem in mensagens)
        {
            saida.WriteLine($"  - {mensagem}");
        }

        return 1;

        string Perguntar(string rotulo)
        {
            saida.Write(rotulo);
            var resposta = LerLinha();
            if (!entradaInterativa)
            {
                saida.WriteLine();
            }

            return resposta;
        }

        string PerguntarSenha(string rotulo)
        {
            saida.Write(rotulo);
            var resposta = entradaInterativa ? LerSemEco() : LerLinha();
            saida.WriteLine();
            return resposta;
        }

        // O Windows PowerShell 5.1 pode mandar um BOM (U+FEFF) no início do texto canalizado;
        // o .NET não o remove, e ele iria parar, invisível, no nome do usuário.
        string LerLinha() => (entrada.ReadLine() ?? "").TrimStart(MarcaDeOrdemDeBytes);
    }

    private static string LerSemEco()
    {
        var senha = new StringBuilder();
        while (true)
        {
            var tecla = Console.ReadKey(intercept: true);
            if (tecla.Key == ConsoleKey.Enter)
            {
                return senha.ToString();
            }

            if (tecla.Key == ConsoleKey.Backspace)
            {
                if (senha.Length > 0)
                {
                    senha.Length--;
                }
            }
            else if (!char.IsControl(tecla.KeyChar))
            {
                senha.Append(tecla.KeyChar);
            }
        }
    }
}
