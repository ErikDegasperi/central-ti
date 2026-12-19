using System.Globalization;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Repositorios;

internal sealed class RepositorioDeConfiguracao(CentralTIDbContext banco) : IRepositorioDeConfiguracao
{
    public async Task<TimeSpan> IntervaloDeRepeticaoAsync(CancellationToken cancelamento)
    {
        var valor = await banco.Set<Configuracao>().AsNoTracking()
            .Where(c => c.Chave == ChavesConfiguracao.IntervaloRepeticaoMinutos)
            .Select(c => c.Valor)
            .SingleOrDefaultAsync(cancelamento);

        // Só a aplicação grava o valor, já validado; o padrão protege a repetição contra um valor estragado à mão.
        return TimeSpan.FromMinutes(
            int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var minutos)
            && minutos is >= RegrasDeAlerta.IntervaloMinimoMinutos and <= RegrasDeAlerta.IntervaloMaximoMinutos
                ? minutos
                : RegrasDeAlerta.IntervaloPadraoMinutos);
    }

    public Task<Configuracao> ObterParaAlterarAsync(string chave, CancellationToken cancelamento) =>
        banco.Set<Configuracao>().SingleAsync(c => c.Chave == chave, cancelamento);

    public Task AnteciparRepeticoesAsync(DateTimeOffset limite, CancellationToken cancelamento) =>
        banco.Set<Demanda>()
            .Where(d => d.Status == StatusDemanda.AguardandoAtendimento && d.ProximoAlertaEm > limite)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.ProximoAlertaEm, limite), cancelamento);
}
