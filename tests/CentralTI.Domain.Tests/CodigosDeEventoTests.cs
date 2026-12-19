using CentralTI.Domain.Entidades;

namespace CentralTI.Domain.Tests;

/// <summary>Os códigos gravados no banco e mostrados na linha do tempo (RN-52, RN-53).</summary>
public class CodigosDeEventoTests
{
    [Fact]
    public void Todo_tipo_de_evento_tem_um_codigo_e_os_codigos_nao_se_repetem()
    {
        Assert.Equal(Enum.GetValues<TipoEvento>().Order(), CodigosDeEvento.PorTipo.Keys.Order());
        Assert.Equal(CodigosDeEvento.PorTipo.Count, CodigosDeEvento.PorTipo.Values.Distinct(StringComparer.Ordinal).Count());
    }
}
