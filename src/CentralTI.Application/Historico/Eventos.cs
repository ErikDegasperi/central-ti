using System.Text.Json;
using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Historico;

/// <summary>
/// Monta os eventos do histórico (RN-52 a RN-54), com o horário do servidor informado pelo caso de uso,
/// e os lê de volta para a linha do tempo.
/// </summary>
internal static class Eventos
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Evento sem demanda: login, usuários e configuração (RN-53).</summary>
    public static HistoricoEvento Administrativo(TipoEvento tipo, Autor autor, DateTimeOffset ocorridoEm, object dados) =>
        Novo(null, tipo, autor, ocorridoEm, null, null, dados);

    /// <summary>
    /// Evento de uma demanda, com o estado anterior e o novo (RN-52, RN-54). A chave de idempotência, se houver,
    /// faz a mesma ação reenviada ser reconhecida (RN-14).
    /// </summary>
    public static HistoricoEvento DaDemanda(
        int demandaId, TipoEvento tipo, Autor autor, DateTimeOffset ocorridoEm,
        StatusDemanda? statusAnterior, StatusDemanda? statusNovo, object dados, string? chaveIdempotencia = null) =>
        Novo(demandaId, tipo, autor, ocorridoEm, statusAnterior, statusNovo, dados, chaveIdempotencia);

    /// <summary>O evento como a linha do tempo o mostra, com o autor e os dados gravados no momento da ação.</summary>
    public static EventoDaDemanda ParaLinhaDoTempo(HistoricoEvento evento)
    {
        // O banco garante que os dados são um objeto JSON (ck_historico_dados).
        var dados = JsonSerializer.Deserialize<DadosDaAcao>(evento.Dados, Json)!;
        return new EventoDaDemanda(
            evento.Id,
            evento.Tipo,
            evento.OcorridoEm,
            new Autor(evento.UsuarioId, evento.UsuarioNome, evento.UsuarioPerfil),
            evento.StatusAnterior,
            evento.StatusNovo,
            dados.Motivo,
            dados.TecnicoAnterior,
            dados.Responsavel,
            dados.LembrarAte,
            dados.Valor,
            dados.Solucao,
            dados.Cobranca,
            dados.Alteracoes);
    }

    /// <summary>Os campos que as ações gravam nos dados do evento; os demais são ignorados.</summary>
    private sealed record DadosDaAcao(
        string? Motivo, UsuarioResumo? TecnicoAnterior, UsuarioResumo? Responsavel, DateTimeOffset? LembrarAte,
        decimal? Valor, string? Solucao, string? Cobranca, IReadOnlyList<AlteracaoDeCampo>? Alteracoes);

    private static HistoricoEvento Novo(
        int? demandaId, TipoEvento tipo, Autor autor, DateTimeOffset ocorridoEm,
        StatusDemanda? statusAnterior, StatusDemanda? statusNovo, object dados, string? chaveIdempotencia = null) => new()
    {
        ChaveIdempotencia = chaveIdempotencia,
        DemandaId = demandaId,
        Tipo = tipo,
        UsuarioId = autor.Id,
        UsuarioNome = autor.Nome,
        UsuarioPerfil = autor.Perfil,
        OcorridoEm = ocorridoEm,
        StatusAnterior = statusAnterior,
        StatusNovo = statusNovo,
        Dados = JsonSerializer.Serialize(dados, Json),
    };
}
