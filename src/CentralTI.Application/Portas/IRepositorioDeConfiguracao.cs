using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Portas;

/// <summary>Configuração do sistema (tabela de chave e valor).</summary>
public interface IRepositorioDeConfiguracao
{
    /// <summary>O intervalo de repetição dos alertas; o padrão, se o valor gravado não for um número válido.</summary>
    Task<TimeSpan> IntervaloDeRepeticaoAsync(CancellationToken cancelamento);

    /// <summary>A configuração, para alterar; é gravada em <see cref="IUnidadeDeTrabalho.SalvarAsync"/>.</summary>
    Task<Configuracao> ObterParaAlterarAsync(string chave, CancellationToken cancelamento);

    /// <summary>Antecipa para <paramref name="limite"/> as repetições das demandas aguardando previstas para depois dele.</summary>
    Task AnteciparRepeticoesAsync(DateTimeOffset limite, CancellationToken cancelamento);
}
