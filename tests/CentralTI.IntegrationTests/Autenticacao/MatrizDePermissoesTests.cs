using System.Net;
using CentralTI.Contracts.Autenticacao;
using CentralTI.Contracts.Configuracao;
using CentralTI.Contracts.Demandas;
using CentralTI.Contracts.Usuarios;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Autenticacao;

/// <summary>
/// SEG-01 (para as rotas que já existem): a matriz da §2 testada pela API, perfil por perfil e ação por ação.
/// O que não é permitido devolve 403 e não altera nada. Cresce a cada etapa, junto com as rotas.
/// </summary>
public sealed class MatrizDePermissoesTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Theory]
    //          perfil                      atende  criar demanda  gerir usuários e configuração
    [InlineData(PerfilUsuario.Recepcao,      false, true,          false)]
    [InlineData(PerfilUsuario.Tecnico,       false, false,         false)]
    [InlineData(PerfilUsuario.Administrador, false, true,          true)]
    [InlineData(PerfilUsuario.Administrador, true,  true,          true)]
    public async Task Cada_perfil_so_faz_pela_API_o_que_a_matriz_permite(
        PerfilUsuario perfil, bool atendeDemandas, bool criarDemanda, bool gerirUsuarios)
    {
        var numeroExistente = await CriarDemandaComoRecepcaoAsync();
        var alvo = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var loginNovo = UsuariosDeTeste.NovoLogin("matriz");
        using var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);
        var api = sessao.Cliente;

        // Demandas: todos consultam a demanda e a linha do tempo (S18); criar, só recepção e administrador.
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda("Matriz", null, "Maria", "TI")),
            criarDemanda, HttpStatusCode.Created);
        await EsperarAsync(api.GetAsync(RotasDeDemandas.Demanda(numeroExistente)), true, HttpStatusCode.OK);
        await EsperarAsync(api.GetAsync(RotasDeDemandas.Historico(numeroExistente)), true, HttpStatusCode.OK);
        // RN-48: todos consultam as próprias ações pela chave (uma chave sem ação registrada: 404, nunca 403).
        await EsperarAsync(api.GetAsync(RotasDeDemandas.Acao(numeroExistente, "sem-acao")), true, HttpStatusCode.NotFound);
        // RN-43: todos consultam as encerradas (só leitura).
        await EsperarAsync(api.GetAsync(RotasDeDemandas.Encerradas), true, HttpStatusCode.OK);
        await EsperarAsync(api.GetAsync(RotasDeDemandas.ResponsaveisDeEncerradas), true, HttpStatusCode.OK);
        // Cobrança das concluídas (27/10/2026): só recepção e administrador (a demanda aguardando: 409, nunca 403).
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Cobranca(numeroExistente), new PedidoDeCobranca(1, "CobrancaRealizada")),
            criarDemanda, HttpStatusCode.Conflict);
        // Corrigir a demanda (19/12/2026): só recepção e administrador (com uma versão que não é a atual: 409, nunca 403).
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Editar(numeroExistente),
            new PedidoDeEdicao(999, "Matriz corrigida", null, "Maria", "TI", null, null)), criarDemanda, HttpStatusCode.Conflict);
        // Link de entrada no navegador (27/10/2026): todos os perfis, para si mesmos.
        await EsperarAsync(api.PostarAsync(RotasDeAutenticacao.LinkDeEntrada, new PedidoDeLinkDeEntrada("/")), true, HttpStatusCode.OK);

        // Usuários: só o administrador.
        await EsperarAsync(api.GetAsync(RotasDeUsuarios.Base), gerirUsuarios, HttpStatusCode.OK);
        await EsperarAsync(api.GetAsync(RotasDeUsuarios.Usuario(alvo.Id)), gerirUsuarios, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeUsuarios.Base,
            new PedidoDeNovoUsuario("Novo", loginNovo, "senha-boa-123", "Tecnico", AtendeDemandas: false)),
            gerirUsuarios, HttpStatusCode.Created);
        await EsperarAsync(api.PutAsync(RotasDeUsuarios.Usuario(alvo.Id),
            new PedidoDeAlteracaoDeUsuario("Nome Alterado", alvo.Login, "Tecnico", AtendeDemandas: false)),
            gerirUsuarios, HttpStatusCode.OK);
        await EsperarAsync(api.PutAsync(RotasDeUsuarios.Senha(alvo.Id), new PedidoDeNovaSenha("senha-boa-123")),
            gerirUsuarios, HttpStatusCode.NoContent);
        await EsperarAsync(api.PostarAsync(RotasDeUsuarios.Desativar(alvo.Id), corpo: null), gerirUsuarios, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeUsuarios.Reativar(alvo.Id), corpo: null), gerirUsuarios, HttpStatusCode.OK);

        // Intervalo de repetição: só o administrador. O valor enviado é o atual (5): o banco é compartilhado, e
        // mudar o intervalo afetaria os outros testes (a mudança é testada em IntervaloDeRepeticaoTests).
        await EsperarAsync(api.GetAsync(RotasDeConfiguracao.Base), gerirUsuarios, HttpStatusCode.OK);
        await EsperarAsync(api.PutAsync(RotasDeConfiguracao.Base, new PedidoDeConfiguracao(5)), gerirUsuarios, HttpStatusCode.OK);

        // Recusado = nada mudou.
        Assert.Equal(criarDemanda ? 1 : 0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from demandas where criada_por_id = $1", sessao.Usuario.Id));
        Assert.Equal(gerirUsuarios ? 1 : 0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from usuarios where login = $1", loginNovo));
        Assert.Equal(gerirUsuarios ? 1 : 0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from usuarios where id = $1 and nome = 'Nome Alterado'", alvo.Id));
        Assert.Equal(gerirUsuarios ? 4 : 0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from historico_eventos where dados->>'usuarioId' = $1", alvo.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Theory]
    //          perfil                      atende  assumir  concluir a de outro  devolver  cancelar
    [InlineData(PerfilUsuario.Recepcao,      false, false,   true,                true,     true)]
    [InlineData(PerfilUsuario.Tecnico,       false, true,    false,               false,    false)]
    [InlineData(PerfilUsuario.Administrador, false, false,   true,                true,     true)]
    [InlineData(PerfilUsuario.Administrador, true,  true,    true,                true,     true)]
    public async Task Cada_perfil_so_faz_nas_demandas_o_que_a_matriz_permite(
        PerfilUsuario perfil, bool atendeDemandas, bool assumir, bool concluirDeOutro, bool devolver, bool cancelar)
    {
        var criador = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Recepcao);
        var outroTecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var paraAssumir = await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
        var paraConcluir = await DemandasDeTeste.CriarAsync(_conexao, criador.Id, StatusDemanda.EmAtendimento, outroTecnico.Id);
        var paraDevolver = await DemandasDeTeste.CriarAsync(_conexao, criador.Id, StatusDemanda.EmAtendimento, outroTecnico.Id);
        var paraCancelar = await DemandasDeTeste.CriarAsync(_conexao, criador.Id);
        using var sessao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, perfil, atendeDemandas);
        var api = sessao.Cliente;

        await EsperarAsync(api.GetAsync(RotasDeDemandas.Fila), true, HttpStatusCode.OK);

        // As respostas ao alerta são de quem pode assumir (os atendentes), antes de assumir.
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.NaoPegar(paraAssumir), corpo: null), assumir, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.LembrarEm1Hora(paraAssumir), corpo: null), assumir, HttpStatusCode.OK);
        Assert.Equal(assumir ? 2 : 0, (await DemandasDeTeste.EventosAsync(_conexao, paraAssumir)).Count);
        Assert.Equal(assumir ? 1 : 0, await UsuariosDeTeste.ContarAsync(_conexao,
            "select count(*) from alertas_tecnico where demanda_id = $1", paraAssumir));

        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Assumir(paraAssumir), corpo: null), assumir, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Concluir(paraConcluir), new PedidoDeConclusao(1)), concluirDeOutro, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Devolver(paraDevolver), new PedidoDeDevolucao(1)), devolver, HttpStatusCode.OK);
        await EsperarAsync(api.PostarAsync(RotasDeDemandas.Cancelar(paraCancelar), new PedidoDeCancelamento(1)), cancelar, HttpStatusCode.OK);

        // Recusado = nada mudou.
        Assert.Equal(assumir ? StatusDemanda.EmAtendimento : StatusDemanda.AguardandoAtendimento,
            (await DemandasDeTeste.LerAsync(_conexao, paraAssumir)).Status);
        Assert.Equal(concluirDeOutro ? StatusDemanda.Concluida : StatusDemanda.EmAtendimento,
            (await DemandasDeTeste.LerAsync(_conexao, paraConcluir)).Status);
        Assert.Equal(devolver ? StatusDemanda.AguardandoAtendimento : StatusDemanda.EmAtendimento,
            (await DemandasDeTeste.LerAsync(_conexao, paraDevolver)).Status);
        Assert.Equal(cancelar ? StatusDemanda.Cancelada : StatusDemanda.AguardandoAtendimento,
            (await DemandasDeTeste.LerAsync(_conexao, paraCancelar)).Status);
    }

    private static async Task EsperarAsync(Task<HttpResponseMessage> chamada, bool permitido, HttpStatusCode sePermitido)
    {
        using var resposta = await chamada;
        Assert.Equal(permitido ? sePermitido : HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    private async Task<int> CriarDemandaComoRecepcaoAsync()
    {
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        using var resposta = await recepcao.Cliente.PostarAsync(RotasDeDemandas.Base, new PedidoDeNovaDemanda("Existente", null, "Maria", "TI"));
        return (await ClienteDaApi.LerAsync<DemandaDto>(resposta)).Numero;
    }
}
