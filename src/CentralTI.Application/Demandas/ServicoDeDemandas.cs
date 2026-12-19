using System.Globalization;
using CentralTI.Application.Alertas;
using CentralTI.Application.Comum;
using CentralTI.Application.Historico;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;

namespace CentralTI.Application.Demandas;

/// <summary>
/// Descrição, local e contato nulos ou vazios: sem eles. Chave de idempotência opcional (RN-14). Local e contato
/// (onde atender e o ramal ou telefone do solicitante) entraram em 19/12/2026, a pedido do usuário.
/// </summary>
public sealed record NovaDemanda(
    string Titulo, string? Descricao, string Solicitante, string Empresa, string? ChaveIdempotencia = null,
    string? Local = null, string? Contato = null);

/// <summary>
/// Os dados que a correção substitui, todos de uma vez (o que não vier é apagado, se for opcional). Mesmas regras da
/// abertura.
/// </summary>
public sealed record DadosDaDemanda(
    string Titulo, string? Descricao, string Solicitante, string Empresa, string? Local, string? Contato);

/// <summary>Uma ação registrada no histórico com uma chave de idempotência (RN-48).</summary>
public sealed record AcaoRegistrada(TipoEvento Tipo, DateTimeOffset OcorridoEm);

/// <summary>
/// Demandas: abertura (T1), consulta, fila, linha do tempo, as transições T2–T5 e as respostas ao alerta. Quem pode abrir, assumir, devolver e cancelar
/// é conferido pelas políticas da API; concluir depende da demanda e é conferido aqui (<see cref="Permissoes.PodeConcluir"/>).
/// </summary>
/// <remarks>
/// Toda transição é uma gravação condicional, na mesma transação do seu evento (RN-11, RN-12): se a demanda
/// já não estiver no estado esperado, nada é gravado e a resposta explica o motivo. Concluir, devolver e
/// cancelar informam a versão que o usuário viu: valem só se ninguém mudou a demanda nesse meio-tempo
/// (assim, quem cancela uma demanda "aguardando" nunca cancela a que acabou de ser assumida — CA-14).
/// Uma ação reenviada com a mesma chave de idempotência é aplicada uma vez e devolve a mesma resposta (RN-14).
/// Só a ação aplicada avisa os conectados (alertas, painéis), depois de gravada; a repetida não avisa de novo.
/// </remarks>
public sealed class ServicoDeDemandas(
    IRepositorioDeDemandas demandas,
    IConsultasDeDemandas consultas,
    IRepositorioDeHistorico historico,
    IRepositorioDeAlertas lembretes,
    IRepositorioDeConfiguracao configuracao,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    ServicoDeAlertas alertas,
    TimeProvider relogio)
{
    private const string NaoEncontrada = "Demanda não encontrada.";
    private const string Mudou = "Esta demanda mudou desde a última atualização. Atualize e tente de novo.";
    private const string Indisponivel = "Esta demanda não está mais disponível.";
    private static readonly CultureInfo PortuguesDoBrasil = CultureInfo.GetCultureInfo("pt-BR");

    // ---------- Abertura e consulta ----------

    /// <summary>
    /// T1: valida e cria a demanda em Aguardando atendimento, com o evento CRIACAO na mesma transação (RN-12).
    /// Depois, alerta todos os atendentes na hora (RN-16); a repetição fica prevista para um intervalo depois (RN-17).
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> CriarAsync(NovaDemanda dados, Autor autor, CancellationToken cancelamento)
    {
        var autorId = IdDe(autor);
        var campos = Normalizar(new DadosDaDemanda(
            dados.Titulo, dados.Descricao, dados.Solicitante, dados.Empresa, dados.Local, dados.Contato));
        var chave = Chave(dados.ChaveIdempotencia);

        var erros = new ErrosDeValidacao();
        ValidarDados(erros, campos);
        ValidarChave(erros, chave);
        if (!erros.Vazio)
        {
            return new Resultado<DemandaDetalhada>.Invalido(erros.PorCampo());
        }

        if (await RepetidaAsync(chave, TipoEvento.Criacao, numero: null, autor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var intervalo = await configuracao.IntervaloDeRepeticaoAsync(cancelamento);
        var agora = relogio.GetUtcNow();
        var demanda = new Demanda
        {
            Titulo = campos.Titulo,
            Descricao = campos.Descricao,
            Solicitante = campos.Solicitante,
            Empresa = campos.Empresa,
            Local = campos.Local,
            Contato = campos.Contato,
            Status = StatusDemanda.AguardandoAtendimento,
            CriadaPorId = autorId,
            CriadaEm = agora,
            ProximoAlertaEm = agora + intervalo,
        };

        try
        {
            // Duas gravações numa transação: o evento leva o número gerado para a demanda.
            await unidadeDeTrabalho.ExecutarEmTransacaoAsync(async () =>
            {
                demandas.Adicionar(demanda);
                await unidadeDeTrabalho.SalvarAsync(cancelamento);
                historico.Adicionar(Eventos.DaDemanda(demanda.Id, TipoEvento.Criacao, autor, agora,
                    statusAnterior: null, statusNovo: StatusDemanda.AguardandoAtendimento, dados: new { }, chave));
                await unidadeDeTrabalho.SalvarAsync(cancelamento);
                return demanda.Id;
            }, cancelamento);
        }
        catch (ConflitoDeUnicidadeException erro) when (erro.Unicidade == Unicidade.ChaveDeIdempotencia)
        {
            // A mesma criação chegou duas vezes ao mesmo tempo: a outra gravou primeiro, e esta foi desfeita.
            return await RepetidaAsync(chave, TipoEvento.Criacao, numero: null, autor, cancelamento)
                ?? throw new InvalidOperationException("Chave de idempotência recusada pelo banco, mas não encontrada.", erro);
        }

        var criada = await ObterAsync(demanda.Id, cancelamento);
        if (criada is Resultado<DemandaDetalhada>.Sucesso { Valor: var detalhada })
        {
            await alertas.AvisarEntradaNaFilaAsync(detalhada, OrigemDoAlerta.Criacao, cancelamento);
        }

        return criada;
    }

    public async Task<Resultado<DemandaDetalhada>> ObterAsync(int numero, CancellationToken cancelamento) =>
        await consultas.ObterAsync(numero, cancelamento) is { } demanda
            ? new Resultado<DemandaDetalhada>.Sucesso(demanda)
            : new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);

    /// <summary>As duas listas do painel (RN-38): Aguardando atendimento e Em atendimento, por ordem de chegada.</summary>
    public async Task<Fila> ObterFilaAsync(CancellationToken cancelamento)
    {
        var emAberto = await consultas.EmAbertoAsync(cancelamento);
        return new Fila(
            emAberto.Where(d => d.Status == StatusDemanda.AguardandoAtendimento).ToList(),
            emAberto.Where(d => d.Status == StatusDemanda.EmAtendimento).ToList());
    }

    /// <summary>A linha do tempo da demanda (RN-42), que todos os perfis veem (S18): um evento por ação, na ordem dos fatos.</summary>
    public async Task<Resultado<IReadOnlyList<EventoDaDemanda>>> ObterHistoricoAsync(int numero, CancellationToken cancelamento) =>
        await consultas.HistoricoAsync(numero, cancelamento) is { } eventos
            ? new Resultado<IReadOnlyList<EventoDaDemanda>>.Sucesso(eventos.Select(Eventos.ParaLinhaDoTempo).ToList())
            : new Resultado<IReadOnlyList<EventoDaDemanda>>.NaoEncontrado(NaoEncontrada);

    /// <summary>Quantas demandas cada página da consulta de encerradas traz.</summary>
    public const int EncerradasPorPagina = 50;

    /// <summary>O maior trecho aceito nos filtros de texto da consulta de encerradas.</summary>
    public const int TamanhoMaximoDoFiltro = 120;

    /// <summary>
    /// RN-43 / CA-33: a consulta de encerradas, que todos os perfis fazem (só leitura). Filtros por período do
    /// encerramento, status, responsável, solicitante e busca por texto; devolve o total encontrado e uma página, das
    /// mais recentes para as mais antigas. Sem BI nem relatórios (C4).
    /// </summary>
    public async Task<Resultado<PaginaDeEncerradas>> ConsultarEncerradasAsync(
        FiltroDeEncerradas filtro, CancellationToken cancelamento)
    {
        var solicitante = TextoDoFiltro(filtro.Solicitante);
        var busca = TextoDoFiltro(filtro.Busca);
        var erros = new ErrosDeValidacao();
        if (filtro.De is { } de && filtro.Ate is { } ate && ate <= de)
        {
            erros.Adicionar("ate", "O fim do período deve ser depois do início.");
        }

        if (filtro.Status is { } status && status is not (StatusDemanda.Concluida or StatusDemanda.Cancelada))
        {
            erros.Adicionar("status", "Escolha Concluída ou Cancelada.");
        }

        if (filtro.Pagina < 1)
        {
            erros.Adicionar("pagina", "A página começa em 1.");
        }

        foreach (var (campo, texto) in new[] { ("solicitante", solicitante), ("busca", busca) })
        {
            if (texto?.Length > TamanhoMaximoDoFiltro)
            {
                erros.Adicionar(campo, string.Create(PortuguesDoBrasil, $"Use no máximo {TamanhoMaximoDoFiltro} caracteres."));
            }
        }

        if (!erros.Vazio)
        {
            return new Resultado<PaginaDeEncerradas>.Invalido(erros.PorCampo());
        }

        var (total, soma, encerradas) = await consultas.EncerradasAsync(
            filtro with { Solicitante = solicitante, Busca = busca },
            (filtro.Pagina - 1) * EncerradasPorPagina, EncerradasPorPagina, cancelamento);
        return new Resultado<PaginaDeEncerradas>.Sucesso(
            new PaginaDeEncerradas(total, soma, filtro.Pagina, EncerradasPorPagina, encerradas));
    }

    /// <summary>Quem pode ser escolhido no filtro de responsável da consulta de encerradas.</summary>
    public Task<IReadOnlyList<UsuarioResumo>> ResponsaveisDeEncerradasAsync(CancellationToken cancelamento) =>
        consultas.ResponsaveisDeEncerradasAsync(cancelamento);

    private static string? TextoDoFiltro(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>
    /// RN-48: a ação que este usuário enviou nesta demanda com esta chave de idempotência foi registrada? Serve ao
    /// cliente que ficou sem resposta: ele confere o resultado em vez de reenviar às cegas. A chave de outro usuário
    /// ou de outra demanda conta como não encontrada (não revela a ação dos outros).
    /// </summary>
    public async Task<Resultado<AcaoRegistrada>> ConsultarAcaoAsync(
        int numero, string chaveIdempotencia, Autor autor, CancellationToken cancelamento)
    {
        var evento = Chave(chaveIdempotencia) is { } chave ? await historico.ObterPorChaveAsync(chave, cancelamento) : null;
        return evento is not null && evento.DemandaId == numero && evento.UsuarioId == IdDe(autor)
            ? new Resultado<AcaoRegistrada>.Sucesso(new AcaoRegistrada(evento.Tipo, evento.OcorridoEm))
            : new Resultado<AcaoRegistrada>.NaoEncontrado("Nenhuma ação sua foi registrada nesta demanda com esta chave.");
    }

    // ---------- Transições ----------

    /// <summary>
    /// T2: o atendente assume. Vale enquanto a demanda estiver aguardando, a qualquer momento (RN-21); na disputa,
    /// o primeiro que gravar vence, e os demais recebem "já foi assumida por {nome}" (RN-22). A repetição para,
    /// e os pop-ups da demanda se fecham em todos os apps (RN-23).
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> AssumirAsync(
        int numero, Autor atendente, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var atendenteId = IdDe(atendente);
        var chave = Chave(chaveIdempotencia);
        if (Validar(chave, motivo: null, versao: null, exigeVersao: false) is { } invalido)
        {
            return invalido;
        }

        if (await RepetidaAsync(chave, TipoEvento.Aceite, numero, atendente, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, atendente, TipoEvento.Aceite, chave,
            () => demandas.AssumirAsync(numero, atendenteId, agora, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Aceite, atendente, agora,
                StatusDemanda.AguardandoAtendimento, StatusDemanda.EmAtendimento, new { }, chave),
            atual => atual.Status switch
            {
                StatusDemanda.EmAtendimento when atual.Responsavel?.Id == atendenteId => "Esta demanda já está com você.",
                StatusDemanda.EmAtendimento => $"Esta demanda já foi assumida por {atual.Responsavel?.Nome}.",
                StatusDemanda.AguardandoAtendimento => Mudou,
                _ => Indisponivel,
            },
            aplicada => alertas.AvisarAceiteAsync(aplicada, atendenteId, cancelamento),
            cancelamento);
    }

    /// <summary>
    /// T3: concluir. O responsável conclui as suas; a recepção e o administrador, qualquer uma (C5). O valor do chamado
    /// e como foi resolvido (pedido do usuário em 26/10/2026) são opcionais; ficam na demanda e no evento CONCLUSAO.
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> ConcluirAsync(
        int numero, int? versao, Autor executor, string? chaveIdempotencia, decimal? valor, string? solucao,
        CancellationToken cancelamento)
    {
        var executorId = IdDe(executor);
        var chave = Chave(chaveIdempotencia);
        solucao = string.IsNullOrWhiteSpace(solucao) ? null : solucao.Trim();
        if (Validar(chave, motivo: null, versao, exigeVersao: true, valor, solucao) is { } invalido)
        {
            return invalido;
        }

        if (await RepetidaAsync(chave, TipoEvento.Conclusao, numero, executor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var lida = await consultas.ObterAsync(numero, cancelamento);
        if (lida is null)
        {
            return new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
        }

        // Estado antes da permissão: se a demanda acabou de ser devolvida (ou encerrada), o técnico deixa de ser
        // o responsável, mas o motivo da recusa é a mudança de estado, não a falta de permissão.
        const string Acao = "concluir";
        if (lida.Versao != versao || lida.Status != StatusDemanda.EmAtendimento)
        {
            return new Resultado<DemandaDetalhada>.Conflito(ExplicarExigindoAtendimento(lida, Acao));
        }

        if (!Permissoes.PodeConcluir(executor.Perfil!.Value, executorId, lida.Responsavel?.Id))
        {
            return new Resultado<DemandaDetalhada>.Proibido(
                "Sem permissão para esta ação: só o responsável, a recepção ou o administrador concluem a demanda.");
        }

        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, executor, TipoEvento.Conclusao, chave,
            () => demandas.ConcluirAsync(numero, lida.Versao, executorId, agora, valor, solucao, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Conclusao, executor, agora,
                StatusDemanda.EmAtendimento, StatusDemanda.Concluida, new { responsavel = lida.Responsavel, valor, solucao }, chave),
            atual => ExplicarExigindoAtendimento(atual, Acao),
            aplicada => alertas.AvisarConclusaoAsync(aplicada, cancelamento),
            cancelamento);
    }

    /// <summary>
    /// Cobrança da concluída (pedido do usuário em 27/10/2026; recepção e administrador, pela política da API): muda a
    /// etapa (A cobrar, Cobrança realizada), nas duas direções, para corrigir um engano. Informa a
    /// versão vista, como as transições; a mudança sobe a versão e fica no histórico (evento COBRANCA).
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> MudarCobrancaAsync(
        int numero, int? versao, EtapaDaCobranca? etapa, Autor executor, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var chave = Chave(chaveIdempotencia);
        if (Validar(chave, motivo: null, versao, exigeVersao: true) is { } invalido)
        {
            return invalido;
        }

        if (etapa is not { } nova)
        {
            return new Resultado<DemandaDetalhada>.Invalido(
                new Dictionary<string, string[]> { ["etapa"] = ["Escolha A cobrar ou Cobrança realizada."] });
        }

        if (await RepetidaAsync(chave, TipoEvento.Cobranca, numero, executor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var lida = await consultas.ObterAsync(numero, cancelamento);
        if (lida is null)
        {
            return new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
        }

        if (lida.Versao != versao || lida.Status != StatusDemanda.Concluida)
        {
            return new Resultado<DemandaDetalhada>.Conflito(ExplicarCobranca(lida));
        }

        if (lida.Cobranca == nova)
        {
            return new Resultado<DemandaDetalhada>.Conflito("A cobrança desta demanda já está nesta etapa.");
        }

        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, executor, TipoEvento.Cobranca, chave,
            () => demandas.MudarCobrancaAsync(numero, lida.Versao, nova, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Cobranca, executor, agora,
                StatusDemanda.Concluida, StatusDemanda.Concluida,
                new { cobrancaAnterior = lida.Cobranca?.ToString(), cobranca = nova.ToString() }, chave),
            ExplicarCobranca,
            aplicada => alertas.AvisarMudancaAsync(aplicada, cancelamento),
            cancelamento);
    }

    private static string ExplicarCobranca(DemandaDetalhada atual) =>
        atual.Status == StatusDemanda.Concluida ? Mudou : "Só demandas concluídas têm cobrança.";

    /// <summary>
    /// T4: devolver à fila (recepção ou administrador). Remove o responsável, registrado como técnico anterior,
    /// e descarta os "Lembrar em 1 hora" da demanda (S13). Todos os atendentes, inclusive o anterior, são
    /// alertados na hora, e a repetição recomeça (CA-16).
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> DevolverAsync(
        int numero, int? versao, string? motivo, Autor executor, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var chave = Chave(chaveIdempotencia);
        motivo = Motivo(motivo);
        if (Validar(chave, motivo, versao, exigeVersao: true) is { } invalido)
        {
            return invalido;
        }

        if (await RepetidaAsync(chave, TipoEvento.Devolucao, numero, executor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var lida = await consultas.ObterAsync(numero, cancelamento);
        if (lida is null)
        {
            return new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
        }

        const string Acao = "devolver à fila";
        if (lida.Versao != versao || lida.Status != StatusDemanda.EmAtendimento)
        {
            return new Resultado<DemandaDetalhada>.Conflito(ExplicarExigindoAtendimento(lida, Acao));
        }

        var intervalo = await configuracao.IntervaloDeRepeticaoAsync(cancelamento);
        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, executor, TipoEvento.Devolucao, chave,
            () => demandas.DevolverAsync(numero, lida.Versao, proximoAlertaEm: agora + intervalo, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Devolucao, executor, agora,
                StatusDemanda.EmAtendimento, StatusDemanda.AguardandoAtendimento,
                new { tecnicoAnterior = lida.Responsavel, motivo }, chave),
            atual => ExplicarExigindoAtendimento(atual, Acao),
            aplicada => alertas.AvisarEntradaNaFilaAsync(aplicada, OrigemDoAlerta.Devolucao, cancelamento),
            cancelamento);
    }

    /// <summary>
    /// T5: cancelar (recepção ou administrador), de Aguardando ou de Em atendimento. A repetição para, os pop-ups se
    /// fecham (RN-23) e a demanda continua consultável.
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> CancelarAsync(
        int numero, int? versao, string? motivo, Autor executor, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var executorId = IdDe(executor);
        var chave = Chave(chaveIdempotencia);
        motivo = Motivo(motivo);
        if (Validar(chave, motivo, versao, exigeVersao: true) is { } invalido)
        {
            return invalido;
        }

        if (await RepetidaAsync(chave, TipoEvento.Cancelamento, numero, executor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var lida = await consultas.ObterAsync(numero, cancelamento);
        if (lida is null)
        {
            return new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
        }

        if (lida.Versao != versao || lida.Status is StatusDemanda.Concluida or StatusDemanda.Cancelada)
        {
            return new Resultado<DemandaDetalhada>.Conflito(ExplicarEncerrada(lida) ?? Mudou);
        }

        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, executor, TipoEvento.Cancelamento, chave,
            () => demandas.CancelarAsync(numero, lida.Versao, executorId, agora, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Cancelamento, executor, agora,
                lida.Status, StatusDemanda.Cancelada, new { motivo, responsavel = lida.Responsavel }, chave),
            atual => ExplicarEncerrada(atual) ?? Mudou,
            aplicada => alertas.AvisarMudancaAsync(aplicada, cancelamento),
            cancelamento);
    }

    /// <summary>
    /// Corrigir os dados (pedido do usuário em 19/12/2026; recepção e administrador, pela política da API): título,
    /// descrição, solicitante, empresa, local e contato, enquanto a demanda está aguardando ou em atendimento. Informa
    /// a versão vista, como as transições; a correção sobe a versão e fica no histórico (evento EDICAO, com o antes e o
    /// depois de cada campo). Não muda o estado, o responsável nem a repetição prevista: não gera alerta novo. Os
    /// pop-ups abertos mostram os dados novos na repetição seguinte.
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> EditarAsync(
        int numero, int? versao, DadosDaDemanda dados, Autor executor, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var campos = Normalizar(dados);
        var chave = Chave(chaveIdempotencia);
        var erros = new ErrosDeValidacao();
        ValidarDados(erros, campos);
        if (versao is null)
        {
            erros.Adicionar("versao", "Informe a versão da demanda (o campo versao da última consulta).");
        }

        ValidarChave(erros, chave);
        if (!erros.Vazio)
        {
            return new Resultado<DemandaDetalhada>.Invalido(erros.PorCampo());
        }

        if (await RepetidaAsync(chave, TipoEvento.Edicao, numero, executor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var lida = await consultas.ObterAsync(numero, cancelamento);
        if (lida is null)
        {
            return new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
        }

        if (lida.Versao != versao || lida.Status is StatusDemanda.Concluida or StatusDemanda.Cancelada)
        {
            return new Resultado<DemandaDetalhada>.Conflito(ExplicarEdicao(lida));
        }

        var alteracoes = Alteracoes(lida, campos);
        if (alteracoes.Count == 0)
        {
            return new Resultado<DemandaDetalhada>.Conflito("Nenhum dado foi alterado.");
        }

        var agora = relogio.GetUtcNow();
        return await TentarAsync(numero, executor, TipoEvento.Edicao, chave,
            () => demandas.EditarAsync(numero, lida.Versao, campos, cancelamento),
            () => Eventos.DaDemanda(numero, TipoEvento.Edicao, executor, agora, lida.Status, lida.Status,
                new { alteracoes }, chave),
            ExplicarEdicao,
            aplicada => alertas.AvisarMudancaAsync(aplicada, cancelamento),
            cancelamento);
    }

    private static string ExplicarEdicao(DemandaDetalhada atual) =>
        atual.Status switch
        {
            StatusDemanda.Concluida => "Esta demanda já foi concluída e não pode mais ser corrigida.",
            StatusDemanda.Cancelada => "Esta demanda já foi cancelada e não pode mais ser corrigida.",
            _ => Mudou,
        };

    /// <summary>Os campos que mudaram, na ordem da tela, com o valor de antes e o novo (nulo = vazio).</summary>
    private static List<AlteracaoDeCampo> Alteracoes(DemandaDetalhada atual, DadosDaDemanda novos)
    {
        var alteracoes = new List<AlteracaoDeCampo>();
        void Comparar(string campo, string? de, string? para)
        {
            if (!string.Equals(de, para, StringComparison.Ordinal))
            {
                alteracoes.Add(new AlteracaoDeCampo(campo, de, para));
            }
        }

        Comparar("titulo", atual.Titulo, novos.Titulo);
        Comparar("solicitante", atual.Solicitante, novos.Solicitante);
        Comparar("empresa", atual.Empresa, novos.Empresa);
        Comparar("local", atual.Local, novos.Local);
        Comparar("contato", atual.Contato, novos.Contato);
        Comparar("descricao", atual.Descricao, novos.Descricao);
        return alteracoes;
    }

    // ---------- Respostas ao alerta ----------

    /// <summary>
    /// Não pegar (RN-18) e Lembrar em 1 hora (RN-20): só valem enquanto a demanda estiver aguardando; depois, "não está
    /// mais disponível" e nada é registrado (RN-26, ALR-11). Cada resposta é um registro daquele atendente naquela
    /// demanda: não muda o estado nem a versão, e Não pegar não impede os alertas seguintes (C2). O pop-up se fecha nos
    /// outros PCs de quem respondeu (RN-50). "Não consigo pegar" saiu a pedido do usuário (26/10/2026).
    /// </summary>
    public async Task<Resultado<DemandaDetalhada>> ResponderAoAlertaAsync(
        int numero, RespostaAoAlerta resposta, Autor atendente, string? chaveIdempotencia, CancellationToken cancelamento)
    {
        var atendenteId = IdDe(atendente);
        var chave = Chave(chaveIdempotencia);
        if (Validar(chave, motivo: null, versao: null, exigeVersao: false) is { } invalido)
        {
            return invalido;
        }

        var tipo = resposta switch
        {
            RespostaAoAlerta.NaoPegar => TipoEvento.NaoPegar,
            RespostaAoAlerta.LembrarEm1Hora => TipoEvento.Lembrar1Hora,
            _ => throw new ArgumentOutOfRangeException(nameof(resposta), resposta, "Resposta desconhecida."),
        };

        if (await RepetidaAsync(chave, tipo, numero, atendente, cancelamento) is { } repetida)
        {
            return repetida;
        }

        var agora = relogio.GetUtcNow();
        DateTimeOffset? lembrarAte = resposta == RespostaAoAlerta.LembrarEm1Hora
            ? EmMicrossegundos(agora + RegrasDeAlerta.DuracaoDoLembrar)
            : null;
        return await TentarAsync(numero, atendente, tipo, chave,
            async () =>
            {
                // Trava a demanda até o fim da transação: um aceite ou cancelamento simultâneo espera esta resposta
                // ser gravada, ou ela vê a demanda já fora da fila e não registra nada.
                if (!await demandas.TravarAguardandoAsync(numero, cancelamento))
                {
                    return false;
                }

                if (lembrarAte is { } ate)
                {
                    await lembretes.LembrarAsync(numero, atendenteId, ate, cancelamento);
                }

                return true;
            },
            () => Eventos.DaDemanda(numero, tipo, atendente, agora,
                StatusDemanda.AguardandoAtendimento, StatusDemanda.AguardandoAtendimento,
                lembrarAte is null ? new { } : (object)new { lembrarAte }, chave),
            _ => Indisponivel,
            _ => alertas.AvisarRespostaAsync(numero, atendenteId, cancelamento),
            cancelamento);
    }

    // ---------- Apoio às transições ----------

    /// <summary>
    /// Faz a gravação condicional e acrescenta o evento, numa transação; se aplicada, avisa os conectados
    /// (<paramref name="aoAplicar"/>). Se não for aplicada, verifica se a mesma ação (mesma chave) foi gravada por
    /// uma requisição simultânea; senão, explica a recusa pelo estado atual.
    /// </summary>
    private async Task<Resultado<DemandaDetalhada>> TentarAsync(
        int numero, Autor autor, TipoEvento tipo, string? chave,
        Func<Task<bool>> gravacaoCondicional, Func<HistoricoEvento> evento,
        Func<DemandaDetalhada, string> explicarRecusa, Func<DemandaDetalhada, Task> aoAplicar, CancellationToken cancelamento)
    {
        bool aplicada;
        try
        {
            aplicada = await unidadeDeTrabalho.ExecutarEmTransacaoAsync(async () =>
            {
                if (!await gravacaoCondicional())
                {
                    return false;
                }

                historico.Adicionar(evento());
                await unidadeDeTrabalho.SalvarAsync(cancelamento);
                return true;
            }, cancelamento);
        }
        catch (ConflitoDeUnicidadeException erro) when (erro.Unicidade == Unicidade.ChaveDeIdempotencia)
        {
            aplicada = false; // a mesma chave já foi gravada: a transição desta requisição foi desfeita
        }

        if (aplicada)
        {
            var resultado = await ObterAsync(numero, cancelamento);
            if (resultado is Resultado<DemandaDetalhada>.Sucesso { Valor: var alterada })
            {
                await aoAplicar(alterada);
            }

            return resultado;
        }

        if (await RepetidaAsync(chave, tipo, numero, autor, cancelamento) is { } repetida)
        {
            return repetida;
        }

        return await consultas.ObterAsync(numero, cancelamento) is { } atual
            ? new Resultado<DemandaDetalhada>.Conflito(explicarRecusa(atual))
            : new Resultado<DemandaDetalhada>.NaoEncontrado(NaoEncontrada);
    }

    /// <summary>
    /// Se a chave já foi usada, a ação é uma repetição: devolve a demanda como está agora (mesma resposta, nada
    /// gravado de novo). Chave usada por outra ação, outra demanda ou outro usuário: conflito.
    /// </summary>
    private async Task<Resultado<DemandaDetalhada>?> RepetidaAsync(
        string? chave, TipoEvento tipo, int? numero, Autor autor, CancellationToken cancelamento)
    {
        if (chave is null || await historico.ObterPorChaveAsync(chave, cancelamento) is not { } evento)
        {
            return null;
        }

        if (evento.Tipo != tipo || evento.UsuarioId != autor.Id || evento.DemandaId is not { } demandaId
            || (numero is not null && demandaId != numero))
        {
            return new Resultado<DemandaDetalhada>.Conflito("Esta chave de idempotência já foi usada em outra ação.");
        }

        return await ObterAsync(demandaId, cancelamento);
    }

    private static string ExplicarExigindoAtendimento(DemandaDetalhada atual, string acao) =>
        ExplicarEncerrada(atual)
        ?? (atual.Status == StatusDemanda.AguardandoAtendimento ? $"Só é possível {acao} uma demanda em atendimento." : Mudou);

    /// <summary>Estados finais: nada os altera (RN-10).</summary>
    private static string? ExplicarEncerrada(DemandaDetalhada atual) => atual.Status switch
    {
        StatusDemanda.Concluida => "Esta demanda já foi concluída.",
        StatusDemanda.Cancelada => "Esta demanda já foi cancelada.",
        _ => null,
    };

    private static Resultado<DemandaDetalhada>? Validar(
        string? chave, string? motivo, int? versao, bool exigeVersao, decimal? valor = null, string? solucao = null)
    {
        var erros = new ErrosDeValidacao();
        if (valor < 0)
        {
            erros.Adicionar("valor", "O valor não pode ser negativo.");
        }
        else if (valor > Demanda.ValorMaximo)
        {
            erros.Adicionar("valor", string.Create(PortuguesDoBrasil, $"O valor máximo é R$ {Demanda.ValorMaximo:N2}."));
        }
        else if (valor is { } informado && decimal.Round(informado, 2) != informado)
        {
            erros.Adicionar("valor", "Use no máximo 2 casas decimais (centavos).");
        }

        if (solucao?.Length > Demanda.TamanhoMaximoSolucao)
        {
            erros.Adicionar("solucao", string.Create(PortuguesDoBrasil,
                $"Como foi resolvido: no máximo {Demanda.TamanhoMaximoSolucao:N0} caracteres."));
        }

        if (exigeVersao && versao is null)
        {
            erros.Adicionar("versao", "Informe a versão da demanda (o campo versao da última consulta).");
        }

        if (motivo?.Length > Demanda.TamanhoMaximoMotivo)
        {
            erros.Adicionar("motivo", $"O motivo tem no máximo {Demanda.TamanhoMaximoMotivo} caracteres.");
        }

        ValidarChave(erros, chave);
        return erros.Vazio ? null : new Resultado<DemandaDetalhada>.Invalido(erros.PorCampo());
    }

    private static void ValidarChave(ErrosDeValidacao erros, string? chave)
    {
        if (chave?.Length > HistoricoEvento.TamanhoMaximoChaveIdempotencia)
        {
            erros.Adicionar("chaveIdempotencia",
                $"A chave de idempotência tem no máximo {HistoricoEvento.TamanhoMaximoChaveIdempotencia} caracteres.");
        }
    }

    /// <summary>Sem espaços nas pontas; os opcionais vazios viram nulos.</summary>
    private static DadosDaDemanda Normalizar(DadosDaDemanda dados) => new(
        (dados.Titulo ?? "").Trim(),
        Opcional(dados.Descricao),
        (dados.Solicitante ?? "").Trim(),
        (dados.Empresa ?? "").Trim(),
        Opcional(dados.Local),
        Opcional(dados.Contato));

    private static string? Opcional(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>As regras dos dados da demanda (§3.1), as mesmas na abertura e na correção.</summary>
    private static void ValidarDados(ErrosDeValidacao erros, DadosDaDemanda campos)
    {
        ValidarObrigatorio(erros, "titulo", campos.Titulo, Demanda.TamanhoMinimoTitulo, Demanda.TamanhoMaximoTitulo,
            "Informe o título.", "O título");
        ValidarObrigatorio(erros, "solicitante", campos.Solicitante, Demanda.TamanhoMinimoSolicitante,
            Demanda.TamanhoMaximoSolicitante, "Informe o solicitante.", "O solicitante");
        ValidarObrigatorio(erros, "empresa", campos.Empresa, Demanda.TamanhoMinimoEmpresa, Demanda.TamanhoMaximoEmpresa,
            "Informe a empresa.", "A empresa");
        if (campos.Descricao?.Length > Demanda.TamanhoMaximoDescricao)
        {
            erros.Adicionar("descricao", string.Create(PortuguesDoBrasil,
                $"A descrição tem no máximo {Demanda.TamanhoMaximoDescricao:N0} caracteres."));
        }

        if (campos.Local?.Length > Demanda.TamanhoMaximoLocal)
        {
            erros.Adicionar("local", $"O local tem no máximo {Demanda.TamanhoMaximoLocal} caracteres.");
        }

        if (campos.Contato?.Length > Demanda.TamanhoMaximoContato)
        {
            erros.Adicionar("contato", $"O contato tem no máximo {Demanda.TamanhoMaximoContato} caracteres.");
        }
    }

    private static void ValidarObrigatorio(
        ErrosDeValidacao erros, string campo, string valor, int minimo, int maximo, string seVazio, string sujeito)
    {
        if (valor.Length == 0)
        {
            erros.Adicionar(campo, seVazio);
        }
        else if (valor.Length < minimo || valor.Length > maximo)
        {
            erros.Adicionar(campo, $"{sujeito} deve ter entre {minimo} e {maximo} caracteres.");
        }
    }

    /// <summary>
    /// Na precisão do banco (microssegundos), para um horário que vai também para os dados do evento: assim o evento
    /// e o valor gravado na tabela mostram exatamente o mesmo horário.
    /// </summary>
    private static DateTimeOffset EmMicrossegundos(DateTimeOffset horario) =>
        horario.AddTicks(-(horario.Ticks % TimeSpan.TicksPerMicrosecond));

    /// <summary>Chave vazia = sem chave.</summary>
    private static string? Chave(string? chave) => string.IsNullOrEmpty(chave) ? null : chave;

    /// <summary>Motivo vazio = sem motivo.</summary>
    private static string? Motivo(string? motivo) => string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();

    private static int IdDe(Autor autor) =>
        autor.Id ?? throw new ArgumentException("Ações em demandas são sempre feitas por um usuário.", nameof(autor));
}
