using System.Net.Http.Json;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CentralTI.IntegrationTests.Infraestrutura;

/// <summary>
/// Demandas criadas direto no banco, já no estado que o teste precisa (sem o evento CRIACAO), e leituras de apoio.
/// Para o fluxo completo pela API, use as rotas.
/// </summary>
public static class DemandasDeTeste
{
    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    /// <summary>
    /// Em atendimento exige <paramref name="responsavelId"/>; os estados finais registram o criador como quem encerrou;
    /// aguardando tem a repetição prevista para 5 minutos depois; a concluída está "A cobrar".
    /// </summary>
    public static async Task<int> CriarAsync(
        string conexao, int criadaPorId, StatusDemanda status = StatusDemanda.AguardandoAtendimento, int? responsavelId = null)
    {
        var agora = DateTimeOffset.UtcNow;
        var final = status is StatusDemanda.Concluida or StatusDemanda.Cancelada;
        await using var contexto = UsuariosDeTeste.Contexto(conexao);
        var demanda = new Demanda
        {
            Titulo = "Demanda de teste",
            Solicitante = "Maria",
            Empresa = "Financeiro",
            Status = status,
            CriadaPorId = criadaPorId,
            CriadaEm = agora,
            ResponsavelId = responsavelId,
            AssumidaEm = responsavelId is null ? null : agora,
            EncerradaEm = final ? agora : null,
            EncerradaPorId = final ? criadaPorId : null,
            ProximoAlertaEm = status == StatusDemanda.AguardandoAtendimento ? agora.AddMinutes(5) : null,
            Cobranca = status == StatusDemanda.Concluida ? EtapaDaCobranca.ACobrar : null,
        };
        contexto.Add(demanda);
        await contexto.SaveChangesAsync(Cancelamento);
        return demanda.Id;
    }

    /// <summary>Várias demandas aguardando, de uma vez só.</summary>
    public static async Task<List<int>> CriarVariasAsync(string conexao, int criadaPorId, int quantidade)
    {
        await using var conexaoBanco = new NpgsqlConnection(conexao);
        await conexaoBanco.OpenAsync(Cancelamento);
        await using var comando = new NpgsqlCommand(
            "insert into demandas (titulo, solicitante, empresa, status, criada_por_id, criada_em, versao, proximo_alerta_em) " +
            "select 'Disputa ' || g, 'Maria', 'TI', 'AguardandoAtendimento', $1, now(), 1, now() + interval '5 minutes' " +
            "from generate_series(1, $2) g returning id", conexaoBanco);
        comando.Parameters.Add(new NpgsqlParameter { Value = criadaPorId });
        comando.Parameters.Add(new NpgsqlParameter { Value = quantidade });
        await using var leitor = await comando.ExecuteReaderAsync(Cancelamento);

        var ids = new List<int>();
        while (await leitor.ReadAsync(Cancelamento))
        {
            ids.Add(leitor.GetInt32(0));
        }

        return ids;
    }

    /// <summary>A demanda como está no banco agora.</summary>
    public static async Task<Demanda> LerAsync(string conexao, int numero)
    {
        await using var contexto = UsuariosDeTeste.Contexto(conexao);
        return await contexto.Set<Demanda>().AsNoTracking().SingleAsync(d => d.Id == numero, Cancelamento);
    }

    /// <summary>Os eventos da demanda, na ordem em que foram gravados.</summary>
    public static async Task<List<HistoricoEvento>> EventosAsync(string conexao, int numero)
    {
        await using var contexto = UsuariosDeTeste.Contexto(conexao);
        return await contexto.Set<HistoricoEvento>().AsNoTracking()
            .Where(e => e.DemandaId == numero).OrderBy(e => e.Id).ToListAsync(Cancelamento);
    }

    public static async Task<DemandaDto> ConsultarAsync(ClienteDaApi cliente, int numero)
    {
        using var resposta = await cliente.GetAsync(RotasDeDemandas.Demanda(numero));
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }

    /// <summary>O "detail" de um ProblemDetails (a mensagem de recusa).</summary>
    public static async Task<string?> MensagemAsync(HttpResponseMessage resposta) =>
        (await resposta.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(Cancelamento))?.Detail;
}
