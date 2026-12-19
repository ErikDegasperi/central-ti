using CentralTI.Application.Demandas;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;

namespace CentralTI.Application.Alertas;

/// <summary>
/// Alertas aos atendentes (§5): na entrada na fila (T1 e T4), a repetição enquanto ninguém assume e o fim do
/// "Lembrar em 1 hora". Também avisa os painéis de cada mudança.
/// </summary>
/// <remarks>
/// Antes de cada alerta agendado, o servidor confere que a demanda ainda aguarda e marca o alerta como feito no
/// banco; só então envia. Assim nada é alertado em dobro, nem depois de um reinício (RN-47, RN-49). Se o servidor
/// cair entre marcar e enviar, esse alerta se perde, e a repetição seguinte o cobre.
/// </remarks>
public sealed class ServicoDeAlertas(
    IRepositorioDeAlertas alertas,
    IRepositorioDeConfiguracao configuracao,
    IAvisosEmTempoReal avisos,
    TimeProvider relogio)
{
    /// <summary>
    /// T1 e T4: alerta na hora os atendentes ativos e livres (RN-16; quem tem demanda em atendimento não recebe, desde
    /// 26/10/2026), inclusive o técnico anterior na devolução (S13), e atualiza os painéis.
    /// </summary>
    public async Task AvisarEntradaNaFilaAsync(DemandaDetalhada demanda, OrigemDoAlerta origem, CancellationToken cancelamento)
    {
        var destinatarios = await alertas.DestinatariosAsync(demanda.Numero, relogio.GetUtcNow(), cancelamento);
        await avisos.AlertarAsync(AlertaDeDemanda.Novo(DemandaParaAlerta.De(demanda), origem), destinatarios, cancelamento);
        await AvisarMudancaAsync(demanda, cancelamento);
    }

    /// <summary>Qualquer transição: os painéis se atualizam e, fora de Aguardando, os pop-ups da demanda se fecham (RN-23).</summary>
    public Task AvisarMudancaAsync(DemandaDetalhada demanda, CancellationToken cancelamento) =>
        avisos.DemandaAlteradaAsync(demanda.Numero, demanda.Versao, demanda.Status, cancelamento);

    /// <summary>
    /// T2 aplicado: os painéis se atualizam, os pop-ups da demanda se fecham, e os outros pop-ups de quem assumiu também
    /// (ele está em atendimento: não recebe alertas até não ter mais nenhuma demanda com ele).
    /// </summary>
    public async Task AvisarAceiteAsync(DemandaDetalhada demanda, int atendenteId, CancellationToken cancelamento)
    {
        await AvisarMudancaAsync(demanda, cancelamento);
        await avisos.AtendenteOcupadoAsync(demanda.Numero, atendenteId, cancelamento);
    }

    /// <summary>T3 aplicado: os painéis se atualizam, os pop-ups se fecham, e a recepção é avisada da nova cobrança.</summary>
    public async Task AvisarConclusaoAsync(DemandaDetalhada demanda, CancellationToken cancelamento)
    {
        await AvisarMudancaAsync(demanda, cancelamento);
        await avisos.NovaCobrancaAsync(demanda, cancelamento);
    }

    /// <summary>Resposta ao alerta: o pop-up se fecha em todos os PCs de quem respondeu (RN-50).</summary>
    public Task AvisarRespostaAsync(int numero, int usuarioId, CancellationToken cancelamento) =>
        avisos.AlertaRespondidoAsync(numero, usuarioId, cancelamento);

    /// <summary>O trabalho de cada verificação do agendador: o fim dos "Lembrar em 1 hora" e as repetições vencidas.</summary>
    /// <param name="intervaloDaVerificacao">
    /// De quanto em quanto tempo o agendador verifica. Se a repetição da mesma demanda estiver prevista até a próxima
    /// verificação, o fim do "Lembrar" não gera alerta próprio: a repetição já inclui o técnico, e ele recebe uma
    /// apresentação só (DUP-03).
    /// </param>
    /// <returns>Quantos alertas foram apresentados.</returns>
    public async Task<int> ProcessarVencidosAsync(TimeSpan intervaloDaVerificacao, CancellationToken cancelamento)
    {
        var agora = relogio.GetUtcNow();
        var apresentados = 0;

        // RN-20: ao fim da hora, se a demanda ainda aguarda, o técnico recebe o alerta e volta à repetição normal.
        foreach (var lembrete in await alertas.LembretesVencidosAsync(agora, cancelamento))
        {
            var numero = lembrete.Demanda.Numero;
            if (!await alertas.EncerrarLembreteAsync(numero, lembrete.TecnicoId, lembrete.LembrarAte, cancelamento)
                || lembrete.Status != StatusDemanda.AguardandoAtendimento
                || lembrete.ProximoAlertaEm <= agora + intervaloDaVerificacao)
            {
                continue;
            }

            // Continua atendente ativo? (pode ter sido desativado durante a hora.)
            if ((await alertas.DestinatariosAsync(numero, agora, cancelamento)).Contains(lembrete.TecnicoId))
            {
                await avisos.AlertarAsync(
                    AlertaDeDemanda.Novo(lembrete.Demanda, OrigemDoAlerta.FimDoLembrar), [lembrete.TecnicoId], cancelamento);
                apresentados++;
            }
        }

        // RN-17: enquanto aguarda, repete para todos os atendentes, exceto quem tem "Lembrar" valendo nela.
        var intervalo = await configuracao.IntervaloDeRepeticaoAsync(cancelamento);
        foreach (var repeticao in await alertas.RepeticoesVencidasAsync(agora, cancelamento))
        {
            var demanda = repeticao.Demanda;
            var proxima = RegrasDeAlerta.ProximaRepeticao(repeticao.Prevista, intervalo, agora);
            if (!await alertas.ReagendarAsync(demanda.Numero, repeticao.Prevista, proxima, cancelamento))
            {
                continue; // assumida, cancelada ou já processada nesse meio-tempo
            }

            var destinatarios = await alertas.DestinatariosAsync(demanda.Numero, agora, cancelamento);
            await avisos.AlertarAsync(AlertaDeDemanda.Novo(demanda, OrigemDoAlerta.Repeticao), destinatarios, cancelamento);
            apresentados++;
        }

        return apresentados;
    }
}
