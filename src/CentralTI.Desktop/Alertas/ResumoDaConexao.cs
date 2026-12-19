using System.Globalization;
using CentralTI.Contracts.Demandas;

namespace CentralTI.Desktop.Alertas;

/// <summary>
/// O resumo de cada (re)conexão (RN-45, CA-28): quantas demandas aguardam atendimento e quantas estão com o técnico.
/// Um só, em vez de um pop-up para cada coisa que aconteceu enquanto o app não ouvia; sem som (não é um alerta).
/// </summary>
/// <param name="Reconexao">Falso na primeira conexão depois do login; verdadeiro quando a conexão voltou.</param>
/// <param name="Em">Quando o resumo foi feito (relógio do PC, só para mostrar).</param>
public sealed record ResumoDaConexao(int Aguardando, int ComVoce, bool Reconexao, DateTimeOffset Em)
{
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static ResumoDaConexao De(FilaDto fila, int usuarioId, bool reconexao, DateTimeOffset em) =>
        new(fila.Aguardando.Count, fila.EmAtendimento.Count(d => d.Responsavel?.Id == usuarioId), reconexao, em);

    public string Titulo => Reconexao ? "Conexão restabelecida" : "Conectado";

    /// <summary>Ex.: "2 aguardando atendimento · 0 com você".</summary>
    public string Texto => string.Create(PtBr, $"{Aguardando} aguardando atendimento · {ComVoce} com você");

    /// <summary>Ex.: "Situação às 14:32".</summary>
    public string Horario(TimeZoneInfo fuso) =>
        "Situação às " + TimeZoneInfo.ConvertTime(Em, fuso).ToString("HH:mm", PtBr);
}
