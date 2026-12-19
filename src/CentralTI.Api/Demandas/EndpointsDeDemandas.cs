using CentralTI.Api.Autenticacao;
using CentralTI.Api.Comum;
using CentralTI.Application.Alertas;
using CentralTI.Application.Demandas;
using CentralTI.Application.Historico;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Api.Demandas;

/// <summary>
/// Demandas (§2): todos os perfis veem a fila, as demandas e a linha do tempo (S18); criar, corrigir, devolver e cancelar =
/// recepção e administrador; assumir e as respostas ao alerta = atendentes; concluir = responsável, recepção ou administrador
/// (conferido no caso de uso). Ação recusada pelo estado atual → 409 com o motivo (ex.: "já foi assumida por {nome}").
/// </summary>
public static class EndpointsDeDemandas
{
    public static IEndpointRouteBuilder MapearDemandas(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup(RotasDeDemandas.Base);
        grupo.MapPost("", CriarAsync).RequireAuthorization(Politicas.CriarDemanda);
        grupo.MapGet("/fila", ObterFilaAsync);
        grupo.MapGet("/encerradas", ConsultarEncerradasAsync);
        grupo.MapGet("/encerradas/responsaveis", ResponsaveisDeEncerradasAsync);
        grupo.MapGet("/{numero:int}", ObterAsync);
        grupo.MapGet("/{numero:int}/historico", ObterHistoricoAsync);
        grupo.MapGet("/{numero:int}/acoes/{chave}", ConsultarAcaoAsync);
        grupo.MapPost("/{numero:int}/assumir", AssumirAsync).RequireAuthorization(Politicas.Atender);
        grupo.MapPost("/{numero:int}/concluir", ConcluirAsync);
        grupo.MapPost("/{numero:int}/devolver", DevolverAsync).RequireAuthorization(Politicas.DevolverOuCancelar);
        grupo.MapPost("/{numero:int}/cancelar", CancelarAsync).RequireAuthorization(Politicas.DevolverOuCancelar);
        grupo.MapPost("/{numero:int}/editar", EditarAsync).RequireAuthorization(Politicas.Editar);
        grupo.MapPost("/{numero:int}/cobranca", MudarCobrancaAsync).RequireAuthorization(Politicas.Cobrar);
        grupo.MapPost("/{numero:int}/nao-pegar", Responder(RespostaAoAlerta.NaoPegar)).RequireAuthorization(Politicas.Atender);
        grupo.MapPost("/{numero:int}/lembrar-em-1-hora", Responder(RespostaAoAlerta.LembrarEm1Hora)).RequireAuthorization(Politicas.Atender);
        return rotas;
    }

    private static async Task<IResult> CriarAsync(
        PedidoDeNovaDemanda pedido, UsuarioDaSessao autor, ServicoDeDemandas demandas, CancellationToken cancelamento)
    {
        var dados = new NovaDemanda(
            pedido.Titulo ?? "", pedido.Descricao, pedido.Solicitante ?? "", pedido.Empresa ?? "", pedido.ChaveIdempotencia,
            pedido.Local, pedido.Contato);
        return Respostas.De(await demandas.CriarAsync(dados, autor.ComoAutor(), cancelamento),
            d => Results.Created(RotasDeDemandas.Demanda(d.Numero), ParaDto(d)));
    }

    private static async Task<IResult> ObterFilaAsync(ServicoDeDemandas demandas, TimeProvider relogio, CancellationToken cancelamento)
    {
        var fila = await demandas.ObterFilaAsync(cancelamento);
        return Results.Ok(new FilaDto(
            fila.Aguardando.Select(ParaDto).ToList(), fila.EmAtendimento.Select(ParaDto).ToList(), relogio.GetUtcNow()));
    }

    /// <summary>RN-43: o status vem pelo nome ("Concluida" ou "Cancelada"); qualquer outro texto é recusado no campo.</summary>
    private static async Task<IResult> ConsultarEncerradasAsync(
        DateTimeOffset? de, DateTimeOffset? ate, string? status, int? responsavel, string? solicitante, string? busca,
        int? pagina, string? cobranca, ServicoDeDemandas demandas, CancellationToken cancelamento)
    {
        StatusDemanda? statusLido = null;
        if (!string.IsNullOrEmpty(status))
        {
            if (!Enum.GetNames<StatusDemanda>().Contains(status, StringComparer.Ordinal))
            {
                return Respostas.Invalido(new Dictionary<string, string[]> { ["status"] = ["Escolha Concluída ou Cancelada."] });
            }

            statusLido = Enum.Parse<StatusDemanda>(status);
        }

        EtapaDaCobranca? cobrancaLida = null;
        if (!string.IsNullOrEmpty(cobranca))
        {
            if (Etapa(cobranca) is not { } etapa)
            {
                return Respostas.Invalido(new Dictionary<string, string[]> { ["cobranca"] = [EtapaInvalida] });
            }

            cobrancaLida = etapa;
        }

        var filtro = new FiltroDeEncerradas(de, ate, statusLido, responsavel, solicitante, busca, pagina ?? 1, cobrancaLida);
        return Respostas.De(await demandas.ConsultarEncerradasAsync(filtro, cancelamento), p => Results.Ok(
            new PaginaDeEncerradasDto(p.Total, p.SomaDoValor, p.Pagina, p.PorPagina, p.Demandas.Select(ParaDto).ToList())));
    }

    private static async Task<IResult> ResponsaveisDeEncerradasAsync(ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Results.Ok((await demandas.ResponsaveisDeEncerradasAsync(cancelamento)).Select(ParaDto).ToList());

    private static async Task<IResult> ObterAsync(int numero, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.ObterAsync(numero, cancelamento), d => Results.Ok(ParaDto(d)));

    private static async Task<IResult> ObterHistoricoAsync(int numero, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.ObterHistoricoAsync(numero, cancelamento), eventos => Results.Ok(eventos.Select(ParaDto).ToList()));

    /// <summary>RN-48: só as ações do próprio usuário; as dos outros respondem 404.</summary>
    private static async Task<IResult> ConsultarAcaoAsync(
        int numero, string chave, UsuarioDaSessao usuario, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.ConsultarAcaoAsync(numero, chave, usuario.ComoAutor(), cancelamento),
            acao => Results.Ok(new AcaoRegistradaDto(acao.Tipo.Codigo(), acao.OcorridoEm)));

    private static async Task<IResult> AssumirAsync(
        int numero, PedidoDeAssumir? pedido, UsuarioDaSessao atendente, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.AssumirAsync(numero, atendente.ComoAutor(), pedido?.ChaveIdempotencia, cancelamento), Ok);

    private static async Task<IResult> ConcluirAsync(
        int numero, PedidoDeConclusao pedido, UsuarioDaSessao executor, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.ConcluirAsync(
            numero, pedido.Versao, executor.ComoAutor(), pedido.ChaveIdempotencia, pedido.Valor, pedido.Solucao,
            cancelamento), Ok);

    private static async Task<IResult> DevolverAsync(
        int numero, PedidoDeDevolucao pedido, UsuarioDaSessao executor, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.DevolverAsync(
            numero, pedido.Versao, pedido.Motivo, executor.ComoAutor(), pedido.ChaveIdempotencia, cancelamento), Ok);

    private static async Task<IResult> CancelarAsync(
        int numero, PedidoDeCancelamento pedido, UsuarioDaSessao executor, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.CancelarAsync(
            numero, pedido.Versao, pedido.Motivo, executor.ComoAutor(), pedido.ChaveIdempotencia, cancelamento), Ok);

    private static async Task<IResult> EditarAsync(
        int numero, PedidoDeEdicao pedido, UsuarioDaSessao executor, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        Respostas.De(await demandas.EditarAsync(
            numero, pedido.Versao,
            new DadosDaDemanda(pedido.Titulo ?? "", pedido.Descricao, pedido.Solicitante ?? "", pedido.Empresa ?? "",
                pedido.Local, pedido.Contato),
            executor.ComoAutor(), pedido.ChaveIdempotencia, cancelamento), Ok);

    private const string EtapaInvalida = "Escolha A cobrar ou Cobrança realizada.";

    /// <summary>A etapa da cobrança pelo nome ("ACobrar" ou "CobrancaRealizada"); qualquer outro texto: nulo.</summary>
    private static EtapaDaCobranca? Etapa(string? nome) =>
        Enum.GetNames<EtapaDaCobranca>().Contains(nome, StringComparer.Ordinal) ? Enum.Parse<EtapaDaCobranca>(nome!) : null;

    private static async Task<IResult> MudarCobrancaAsync(
        int numero, PedidoDeCobranca pedido, UsuarioDaSessao executor, ServicoDeDemandas demandas, CancellationToken cancelamento) =>
        !string.IsNullOrEmpty(pedido.Etapa) && Etapa(pedido.Etapa) is null
            ? Respostas.Invalido(new Dictionary<string, string[]> { ["etapa"] = [EtapaInvalida] })
            : Respostas.De(await demandas.MudarCobrancaAsync(
                numero, pedido.Versao, Etapa(pedido.Etapa), executor.ComoAutor(), pedido.ChaveIdempotencia, cancelamento), Ok);

    /// <summary>O mesmo endpoint para as duas respostas ao alerta (corpo opcional).</summary>
    private static Delegate Responder(RespostaAoAlerta resposta) =>
        async (int numero, PedidoDeRespostaAoAlerta? pedido, UsuarioDaSessao atendente,
            ServicoDeDemandas demandas, CancellationToken cancelamento) =>
            Respostas.De(await demandas.ResponderAoAlertaAsync(
                numero, resposta, atendente.ComoAutor(), pedido?.ChaveIdempotencia, cancelamento), Ok);

    private static IResult Ok(DemandaDetalhada demanda) => Results.Ok(ParaDto(demanda));

    private static DemandaDto ParaDto(DemandaDetalhada d) => new(
        d.Numero,
        d.Titulo,
        d.Descricao,
        d.Solicitante,
        d.Empresa,
        d.Status.ToString(),
        ParaDto(d.CriadaPor),
        d.CriadaEm,
        d.Responsavel is null ? null : ParaDto(d.Responsavel),
        d.AssumidaEm,
        d.EncerradaPor is null ? null : ParaDto(d.EncerradaPor),
        d.EncerradaEm,
        d.Versao,
        d.Valor,
        d.Solucao,
        d.Cobranca?.ToString(),
        d.Local,
        d.Contato);

    private static UsuarioResumoDto ParaDto(UsuarioResumo usuario) => new(usuario.Id, usuario.Nome);

    private static EventoDaDemandaDto ParaDto(EventoDaDemanda e) => new(
        e.Id,
        e.Tipo.Codigo(),
        e.OcorridoEm,
        new AutorDoEventoDto(e.Autor.Id, e.Autor.Nome, e.Autor.Perfil?.ToString()),
        e.StatusAnterior?.ToString(),
        e.StatusNovo?.ToString(),
        e.Motivo,
        e.TecnicoAnterior is null ? null : ParaDto(e.TecnicoAnterior),
        e.Responsavel is null ? null : ParaDto(e.Responsavel),
        e.LembrarAte,
        e.Valor,
        e.Solucao,
        e.Cobranca,
        e.Alteracoes?.Select(a => new AlteracaoDto(a.Campo, a.De, a.Para)).ToList());
}
