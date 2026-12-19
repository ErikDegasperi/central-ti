using System.Globalization;
using CentralTI.Application.Comum;
using CentralTI.Application.Historico;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;

namespace CentralTI.Application.Configuracoes;

/// <summary>Configuração do sistema: o intervalo de repetição dos alertas (§3.2), que só o administrador altera.</summary>
public sealed class ServicoDeConfiguracao(
    IRepositorioDeConfiguracao configuracoes,
    IRepositorioDeHistorico historico,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider relogio)
{
    public async Task<int> ObterIntervaloAsync(CancellationToken cancelamento) =>
        (int)(await configuracoes.IntervaloDeRepeticaoAsync(cancelamento)).TotalMinutes;

    /// <summary>
    /// Valida (1 a 60 minutos) e grava o novo intervalo, com o evento CONFIGURACAO_ALTERADA na mesma transação
    /// (RN-53). Vale também para as demandas que já aguardam: a repetição de cada uma acontece em até um novo
    /// intervalo (ALR-10). Sem mudança, nada é gravado.
    /// </summary>
    public async Task<Resultado<int>> AlterarIntervaloAsync(int? minutos, Autor autor, CancellationToken cancelamento)
    {
        if (minutos is not ({ } novo and >= RegrasDeAlerta.IntervaloMinimoMinutos and <= RegrasDeAlerta.IntervaloMaximoMinutos))
        {
            var erros = new ErrosDeValidacao();
            erros.Adicionar("intervaloRepeticaoMinutos", minutos is null
                ? "Informe o intervalo de repetição, em minutos."
                : $"O intervalo de repetição vai de {RegrasDeAlerta.IntervaloMinimoMinutos} a {RegrasDeAlerta.IntervaloMaximoMinutos} minutos.");
            return new Resultado<int>.Invalido(erros.PorCampo());
        }

        var anterior = await ObterIntervaloAsync(cancelamento);
        if (anterior == novo)
        {
            return new Resultado<int>.Sucesso(novo);
        }

        var agora = relogio.GetUtcNow();
        var configuracao = await configuracoes.ObterParaAlterarAsync(ChavesConfiguracao.IntervaloRepeticaoMinutos, cancelamento);
        configuracao.Valor = novo.ToString(CultureInfo.InvariantCulture);
        configuracao.AlteradoPorId = autor.Id;
        configuracao.AlteradoEm = agora;
        historico.Adicionar(Eventos.Administrativo(TipoEvento.ConfiguracaoAlterada, autor, agora,
            new { chave = ChavesConfiguracao.IntervaloRepeticaoMinutos, de = anterior, para = novo }));

        await unidadeDeTrabalho.ExecutarEmTransacaoAsync(async () =>
        {
            await unidadeDeTrabalho.SalvarAsync(cancelamento);
            await configuracoes.AnteciparRepeticoesAsync(agora + TimeSpan.FromMinutes(novo), cancelamento);
            return true;
        }, cancelamento);

        return new Resultado<int>.Sucesso(novo);
    }
}
