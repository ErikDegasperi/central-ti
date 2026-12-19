using CentralTI.Application.Comum;
using CentralTI.Application.Historico;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Autenticacao;

/// <summary>Login com contas locais (S2) e validação da sessão a cada requisição.</summary>
public sealed class ServicoDeAutenticacao(
    IRepositorioDeUsuarios usuarios,
    IRepositorioDeHistorico historico,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IHashDeSenha hashDeSenha,
    TimeProvider relogio)
{
    /// <summary>
    /// Confere login e senha. Toda tentativa com os campos preenchidos vira um evento
    /// LOGIN_SUCESSO ou LOGIN_FALHA (RN-53), com o motivo da falha e a origem (endereço IP).
    /// </summary>
    /// <remarks>
    /// Quando o login não existe, o texto digitado <b>não</b> é registrado: o histórico é permanente,
    /// e é comum alguém digitar a senha no campo do login.
    /// </remarks>
    public async Task<ResultadoDoLogin> EntrarAsync(string login, string senha, string? origem, CancellationToken cancelamento)
    {
        login = login.Trim();

        var erros = new ErrosDeValidacao();
        if (login.Length == 0)
        {
            erros.Adicionar("login", "Informe o login.");
        }
        else if (login.Length > Usuario.TamanhoMaximoLogin)
        {
            erros.Adicionar("login", $"O login tem no máximo {Usuario.TamanhoMaximoLogin} caracteres.");
        }

        if (senha.Length == 0)
        {
            erros.Adicionar("senha", "Informe a senha.");
        }
        else if (senha.Length > Usuario.TamanhoMaximoSenha)
        {
            erros.Adicionar("senha", $"A senha tem no máximo {Usuario.TamanhoMaximoSenha} caracteres.");
        }

        if (!erros.Vazio)
        {
            return new ResultadoDoLogin.Invalido(erros.PorCampo());
        }

        var usuario = await usuarios.ObterPorLoginAsync(login, cancelamento);
        if (usuario is null)
        {
            // Mesmo custo de uma senha real: o tempo de resposta não revela se o login existe.
            _ = hashDeSenha.Verificar(senha, hashDeSenha.HashFicticio);
            await RegistrarAsync(TipoEvento.LoginFalha, Autor.Anonimo, new { motivo = "login_inexistente", ip = origem }, cancelamento);
            return new ResultadoDoLogin.Recusado();
        }

        var motivo = !hashDeSenha.Verificar(senha, usuario.SenhaHash) ? "senha_incorreta"
            : !usuario.Ativo ? "usuario_inativo"
            : null;

        if (motivo is not null)
        {
            await RegistrarAsync(TipoEvento.LoginFalha, Autor.De(usuario), new { motivo, ip = origem }, cancelamento);
            return new ResultadoDoLogin.Recusado();
        }

        await RegistrarAsync(TipoEvento.LoginSucesso, Autor.De(usuario), new { ip = origem }, cancelamento);
        return new ResultadoDoLogin.Sucesso(usuario);
    }

    /// <summary>
    /// Confere se a sessão ainda vale: o usuário existe, está ativo e a senha não mudou desde o login
    /// (<see cref="CarimboDeSessao"/>). Devolve o usuário como está no banco agora (perfil e
    /// "Atende demandas" atuais), ou nulo se a sessão deve ser encerrada.
    /// </summary>
    public async Task<Usuario?> ValidarSessaoAsync(int usuarioId, string carimbo, CancellationToken cancelamento)
    {
        var usuario = await usuarios.ObterPorIdAsync(usuarioId, cancelamento);
        return usuario is { Ativo: true } && string.Equals(CarimboDeSessao.De(usuario), carimbo, StringComparison.Ordinal)
            ? usuario
            : null;
    }

    /// <summary>
    /// Entrada no navegador pelo link do app (ajuste de 27/10/2026): a sessão do app precisa valer agora (usuário ativo,
    /// senha não trocada). Registra LOGIN_SUCESSO, com <c>via = "link_do_app"</c>, como qualquer entrada (RN-53).
    /// </summary>
    public async Task<Usuario?> EntrarPorLinkAsync(int usuarioId, string carimbo, string? origem, CancellationToken cancelamento)
    {
        var usuario = await ValidarSessaoAsync(usuarioId, carimbo, cancelamento);
        if (usuario is not null)
        {
            await RegistrarAsync(TipoEvento.LoginSucesso, Autor.De(usuario), new { ip = origem, via = "link_do_app" }, cancelamento);
        }

        return usuario;
    }

    private Task RegistrarAsync(TipoEvento tipo, Autor autor, object dados, CancellationToken cancelamento)
    {
        historico.Adicionar(Eventos.Administrativo(tipo, autor, relogio.GetUtcNow(), dados));
        return unidadeDeTrabalho.SalvarAsync(cancelamento);
    }
}
