using CentralTI.Application.Comum;
using CentralTI.Application.Historico;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Usuarios;

/// <summary><see cref="Perfil"/> nulo: não informado ou inválido (vira erro no campo).</summary>
public sealed record NovoUsuario(string Nome, string Login, string Senha, PerfilUsuario? Perfil, bool AtendeDemandas);

/// <summary>Dados cadastrais alteráveis. Senha e situação (ativo) têm operações próprias.</summary>
public sealed record AlteracaoDeUsuario(string Nome, string Login, PerfilUsuario? Perfil, bool AtendeDemandas);

/// <summary>
/// Cadastro de usuários (contas locais), feito pelo administrador. Toda mudança grava, na mesma transação,
/// o evento USUARIO_CRIADO, USUARIO_ALTERADO ou USUARIO_DESATIVADO (RN-53), nunca com a senha.
/// </summary>
/// <remarks>
/// O administrador não muda o próprio perfil nem se desativa: assim sempre resta ao menos um administrador
/// ativo (quem fez a última mudança). Pela linha de comando do servidor sempre é possível criar outro.
/// </remarks>
public sealed class ServicoDeUsuarios(
    IRepositorioDeUsuarios usuarios,
    IRepositorioDeHistorico historico,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IHashDeSenha hashDeSenha,
    IAvisosEmTempoReal avisos,
    TimeProvider relogio)
{
    private const string NaoEncontrado = "Usuário não encontrado.";
    private const string MensagemLoginRepetido = "Já existe um usuário com este login.";

    public Task<IReadOnlyList<Usuario>> ListarAsync(CancellationToken cancelamento) =>
        usuarios.ListarAsync(cancelamento);

    public async Task<Resultado<Usuario>> ObterAsync(int id, CancellationToken cancelamento) =>
        await usuarios.ObterPorIdAsync(id, cancelamento) is { } usuario
            ? new Resultado<Usuario>.Sucesso(usuario)
            : new Resultado<Usuario>.NaoEncontrado(NaoEncontrado);

    /// <summary>Valida e cria o usuário, ativo.</summary>
    public async Task<Resultado<Usuario>> CriarAsync(NovoUsuario dados, Autor autor, CancellationToken cancelamento)
    {
        var nome = dados.Nome.Trim();
        var login = dados.Login.Trim();

        var erros = new ErrosDeValidacao();
        ValidarNome(nome, erros);
        await ValidarLoginAsync(login, usuarioId: null, erros, cancelamento);
        ValidarSenha(dados.Senha, erros);
        ValidarPerfil(dados.Perfil, dados.AtendeDemandas, erros);
        if (!erros.Vazio)
        {
            return new Resultado<Usuario>.Invalido(erros.PorCampo());
        }

        var agora = relogio.GetUtcNow();
        var usuario = new Usuario
        {
            Nome = nome,
            Login = login,
            SenhaHash = hashDeSenha.Gerar(dados.Senha),
            Perfil = dados.Perfil!.Value,
            AtendeDemandas = dados.AtendeDemandas,
            Ativo = true,
            CriadoEm = agora,
        };

        try
        {
            // Duas gravações numa transação: o evento leva o identificador gerado para o usuário.
            await unidadeDeTrabalho.ExecutarEmTransacaoAsync(async () =>
            {
                usuarios.Adicionar(usuario);
                await unidadeDeTrabalho.SalvarAsync(cancelamento);
                historico.Adicionar(Eventos.Administrativo(TipoEvento.UsuarioCriado, autor, agora, new
                {
                    usuarioId = usuario.Id,
                    login,
                    nome,
                    perfil = usuario.Perfil.ToString(),
                    atendeDemandas = usuario.AtendeDemandas,
                }));
                await unidadeDeTrabalho.SalvarAsync(cancelamento);
                return usuario;
            }, cancelamento);
        }
        catch (ConflitoDeUnicidadeException erro) when (erro.Unicidade == Unicidade.LoginDoUsuario)
        {
            return LoginRepetido<Usuario>();
        }

        return new Resultado<Usuario>.Sucesso(usuario);
    }

    /// <summary>Altera nome, login, perfil e "Atende demandas". Sem mudança, nada é gravado.</summary>
    public async Task<Resultado<Usuario>> AlterarAsync(int id, AlteracaoDeUsuario dados, Autor autor, CancellationToken cancelamento)
    {
        var usuario = await usuarios.ObterPorIdAsync(id, cancelamento);
        if (usuario is null)
        {
            return new Resultado<Usuario>.NaoEncontrado(NaoEncontrado);
        }

        var nome = dados.Nome.Trim();
        var login = dados.Login.Trim();

        var erros = new ErrosDeValidacao();
        ValidarNome(nome, erros);
        await ValidarLoginAsync(login, usuario.Id, erros, cancelamento);
        ValidarPerfil(dados.Perfil, dados.AtendeDemandas, erros);
        if (autor.Id == usuario.Id && dados.Perfil is { } perfilPedido && perfilPedido != usuario.Perfil)
        {
            erros.Adicionar("perfil", "Você não pode mudar o próprio perfil.");
        }

        if (!erros.Vazio)
        {
            return new Resultado<Usuario>.Invalido(erros.PorCampo());
        }

        var perfil = dados.Perfil!.Value;
        var alteracoes = new Dictionary<string, Alteracao>();
        Comparar(alteracoes, "nome", usuario.Nome, nome);
        Comparar(alteracoes, "login", usuario.Login, login);
        Comparar(alteracoes, "perfil", usuario.Perfil.ToString(), perfil.ToString());
        Comparar(alteracoes, "atendeDemandas", usuario.AtendeDemandas, dados.AtendeDemandas);
        if (alteracoes.Count == 0)
        {
            return new Resultado<Usuario>.Sucesso(usuario);
        }

        var loginAnterior = usuario.Login;
        usuario.Nome = nome;
        usuario.Login = login;
        usuario.Perfil = perfil;
        usuario.AtendeDemandas = dados.AtendeDemandas;
        historico.Adicionar(Eventos.Administrativo(TipoEvento.UsuarioAlterado, autor, relogio.GetUtcNow(),
            new { usuarioId = usuario.Id, login = loginAnterior, alteracoes }));

        try
        {
            await unidadeDeTrabalho.SalvarAsync(cancelamento);
        }
        catch (ConflitoDeUnicidadeException erro) when (erro.Unicidade == Unicidade.LoginDoUsuario)
        {
            return LoginRepetido<Usuario>();
        }

        return new Resultado<Usuario>.Sucesso(usuario);
    }

    /// <summary>
    /// Define uma nova senha. As sessões abertas do usuário se encerram (ver CarimboDeSessao), e as conexões em tempo
    /// real dele caem: ao reconectar, a sessão é conferida de novo.
    /// </summary>
    public async Task<Resultado<Usuario>> RedefinirSenhaAsync(int id, string senha, Autor autor, CancellationToken cancelamento)
    {
        var usuario = await usuarios.ObterPorIdAsync(id, cancelamento);
        if (usuario is null)
        {
            return new Resultado<Usuario>.NaoEncontrado(NaoEncontrado);
        }

        var erros = new ErrosDeValidacao();
        ValidarSenha(senha, erros);
        if (!erros.Vazio)
        {
            return new Resultado<Usuario>.Invalido(erros.PorCampo());
        }

        usuario.SenhaHash = hashDeSenha.Gerar(senha);
        historico.Adicionar(Eventos.Administrativo(TipoEvento.UsuarioAlterado, autor, relogio.GetUtcNow(),
            new { usuarioId = usuario.Id, login = usuario.Login, senhaRedefinida = true }));
        await unidadeDeTrabalho.SalvarAsync(cancelamento);
        avisos.EncerrarConexoes(usuario.Id);
        return new Resultado<Usuario>.Sucesso(usuario);
    }

    /// <summary>
    /// Desativa: o usuário perde a sessão e as conexões em tempo real na hora, não entra mais e não recebe alertas
    /// (ALR-12). Nada é apagado.
    /// </summary>
    public async Task<Resultado<Usuario>> DesativarAsync(int id, Autor autor, CancellationToken cancelamento)
    {
        var usuario = await usuarios.ObterPorIdAsync(id, cancelamento);
        if (usuario is null)
        {
            return new Resultado<Usuario>.NaoEncontrado(NaoEncontrado);
        }

        if (autor.Id == usuario.Id)
        {
            return new Resultado<Usuario>.Conflito("Você não pode desativar o próprio usuário.");
        }

        if (!usuario.Ativo)
        {
            return new Resultado<Usuario>.Sucesso(usuario);
        }

        usuario.Ativo = false;
        historico.Adicionar(Eventos.Administrativo(TipoEvento.UsuarioDesativado, autor, relogio.GetUtcNow(),
            new { usuarioId = usuario.Id, login = usuario.Login }));
        await unidadeDeTrabalho.SalvarAsync(cancelamento);
        avisos.EncerrarConexoes(usuario.Id);
        return new Resultado<Usuario>.Sucesso(usuario);
    }

    /// <summary>Reativa um usuário desativado (evento USUARIO_ALTERADO).</summary>
    public async Task<Resultado<Usuario>> ReativarAsync(int id, Autor autor, CancellationToken cancelamento)
    {
        var usuario = await usuarios.ObterPorIdAsync(id, cancelamento);
        if (usuario is null)
        {
            return new Resultado<Usuario>.NaoEncontrado(NaoEncontrado);
        }

        if (usuario.Ativo)
        {
            return new Resultado<Usuario>.Sucesso(usuario);
        }

        usuario.Ativo = true;
        historico.Adicionar(Eventos.Administrativo(TipoEvento.UsuarioAlterado, autor, relogio.GetUtcNow(), new
        {
            usuarioId = usuario.Id,
            login = usuario.Login,
            alteracoes = new Dictionary<string, Alteracao> { ["ativo"] = new(false, true) },
        }));
        await unidadeDeTrabalho.SalvarAsync(cancelamento);
        return new Resultado<Usuario>.Sucesso(usuario);
    }

    // ---------- Validações (especificação §3.2) ----------

    private static void ValidarNome(string nome, ErrosDeValidacao erros)
    {
        if (nome.Length is < Usuario.TamanhoMinimoNome or > Usuario.TamanhoMaximoNome)
        {
            erros.Adicionar("nome", $"O nome deve ter entre {Usuario.TamanhoMinimoNome} e {Usuario.TamanhoMaximoNome} caracteres.");
        }
    }

    private async Task ValidarLoginAsync(string login, int? usuarioId, ErrosDeValidacao erros, CancellationToken cancelamento)
    {
        if (login.Length == 0)
        {
            erros.Adicionar("login", "Informe o login.");
        }
        else if (login.Length > Usuario.TamanhoMaximoLogin)
        {
            erros.Adicionar("login", $"O login tem no máximo {Usuario.TamanhoMaximoLogin} caracteres.");
        }
        else if (await usuarios.ObterPorLoginAsync(login, cancelamento) is { } existente && existente.Id != usuarioId)
        {
            erros.Adicionar("login", MensagemLoginRepetido);
        }
    }

    private static void ValidarSenha(string senha, ErrosDeValidacao erros)
    {
        if (senha.Length < Usuario.TamanhoMinimoSenha)
        {
            erros.Adicionar("senha", $"A senha deve ter no mínimo {Usuario.TamanhoMinimoSenha} caracteres.");
        }
        else if (senha.Length > Usuario.TamanhoMaximoSenha)
        {
            erros.Adicionar("senha", $"A senha tem no máximo {Usuario.TamanhoMaximoSenha} caracteres.");
        }
    }

    private static void ValidarPerfil(PerfilUsuario? perfil, bool atendeDemandas, ErrosDeValidacao erros)
    {
        if (perfil is null)
        {
            erros.Adicionar("perfil", "Informe o perfil: Recepcao, Tecnico ou Administrador.");
        }
        else if (atendeDemandas && perfil != PerfilUsuario.Administrador)
        {
            erros.Adicionar("atendeDemandas", "Só o administrador pode ter \"Atende demandas\".");
        }
    }

    private static Resultado<T> LoginRepetido<T>()
    {
        var erros = new ErrosDeValidacao();
        erros.Adicionar("login", MensagemLoginRepetido);
        return new Resultado<T>.Invalido(erros.PorCampo());
    }

    private static void Comparar<T>(Dictionary<string, Alteracao> alteracoes, string campo, T antes, T depois)
    {
        if (!EqualityComparer<T>.Default.Equals(antes, depois))
        {
            alteracoes[campo] = new Alteracao(antes, depois);
        }
    }

    /// <summary>Valor anterior e novo de um campo, no evento USUARIO_ALTERADO.</summary>
    private sealed record Alteracao(object? De, object? Para);
}
