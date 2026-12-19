using System.Globalization;
using CentralTI.Application.Alertas;
using CentralTI.Application.Demandas;
using CentralTI.Application.Portas;
using CentralTI.Contracts.TempoReal;
using CentralTI.Domain.Entidades;
using Microsoft.AspNetCore.SignalR;

namespace CentralTI.Api.Realtime;

/// <summary>
/// Envia os avisos pelas conexões em tempo real. Os envios de alerta ficam só no log técnico, não no histórico (RN-55).
/// </summary>
/// <remarks>
/// As mensagens de uma conexão chegam na ordem em que foram enviadas. Um alerta e o aviso de que a demanda saiu da
/// fila podem se cruzar quando são enviados ao mesmo tempo (repetição × aceite); por isso cada alerta leva a versão
/// da demanda, e o cliente descarta o que for mais antigo que a última mudança.
/// </remarks>
public sealed class AvisosPorSignalR(
    IHubContext<HubDaCentral> hub, RegistroDeConexoes registro, ILogger<AvisosPorSignalR> log) : IAvisosEmTempoReal
{
    public async Task AlertarAsync(AlertaDeDemanda alerta, IReadOnlyCollection<int> usuarios, CancellationToken cancelamento)
    {
        if (usuarios.Count > 0)
        {
            await hub.Clients.Users(usuarios.Select(Texto).ToList()).SendAsync(EventosDeTempoReal.Alerta, ParaDto(alerta), cancelamento);
        }

        log.LogInformation("Alerta {Alerta} da demanda #{Numero} ({Origem}, versão {Versao}) enviado a {Quantidade} atendente(s): {Usuarios}.",
            alerta.Id, alerta.Numero, alerta.Origem, alerta.Versao, usuarios.Count, string.Join(", ", usuarios));
    }

    public Task DemandaAlteradaAsync(int numero, int versao, StatusDemanda status, CancellationToken cancelamento) =>
        hub.Clients.All.SendAsync(EventosDeTempoReal.DemandaAlterada, new DemandaAlteradaDto(numero, versao, status.ToString()), cancelamento);

    public Task NovaCobrancaAsync(DemandaDetalhada demanda, CancellationToken cancelamento) =>
        hub.Clients.Group(HubDaCentral.GrupoDaCobranca).SendAsync(EventosDeTempoReal.NovaCobranca,
            new NovaCobrancaDto(demanda.Numero, demanda.Titulo, demanda.Empresa, demanda.Valor,
                demanda.EncerradaPor!.Id, demanda.EncerradaPor.Nome), cancelamento);

    public Task AlertaRespondidoAsync(int numero, int usuarioId, CancellationToken cancelamento) =>
        hub.Clients.User(Texto(usuarioId)).SendAsync(EventosDeTempoReal.AlertaRespondido, new AlertaRespondidoDto(numero), cancelamento);

    public Task AtendenteOcupadoAsync(int numero, int usuarioId, CancellationToken cancelamento) =>
        hub.Clients.User(Texto(usuarioId)).SendAsync(EventosDeTempoReal.AtendenteOcupado, new AtendenteOcupadoDto(numero), cancelamento);

    public void EncerrarConexoes(int usuarioId)
    {
        var encerradas = registro.Encerrar(usuarioId);
        log.LogInformation("{Quantidade} conexão(ões) em tempo real do usuário {Usuario} encerrada(s).", encerradas, usuarioId);
    }

    /// <summary>O identificador do usuário na conexão (o NameIdentifier da sessão).</summary>
    private static string Texto(int usuarioId) => usuarioId.ToString(CultureInfo.InvariantCulture);

    private static AlertaDto ParaDto(AlertaDeDemanda a) => new(
        a.Id,
        a.Origem switch
        {
            OrigemDoAlerta.Criacao => OrigensDoAlerta.Criacao,
            OrigemDoAlerta.Devolucao => OrigensDoAlerta.Devolucao,
            OrigemDoAlerta.Repeticao => OrigensDoAlerta.Repeticao,
            OrigemDoAlerta.FimDoLembrar => OrigensDoAlerta.FimDoLembrar,
            _ => throw new ArgumentOutOfRangeException(nameof(a), a.Origem, "Origem de alerta desconhecida."),
        },
        a.Numero,
        a.Versao,
        a.Titulo,
        a.Solicitante,
        a.Empresa,
        a.CriadaEm,
        a.InicioDaDescricao,
        a.Local,
        a.Contato);
}
