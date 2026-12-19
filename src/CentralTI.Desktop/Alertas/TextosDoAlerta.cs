using System.Globalization;
using CentralTI.Contracts.TempoReal;

namespace CentralTI.Desktop.Alertas;

/// <summary>
/// Os textos do pop-up (RN-32). Os dados da demanda (título, solicitante, empresa, início da descrição) vão para a
/// tela como vieram, sempre como texto puro (RN-06): o pop-up não interpreta marcação. Horário absoluto, do servidor,
/// no fuso do PC; nunca "há X min", que dependeria do relógio do PC.
/// </summary>
public static class TextosDoAlerta
{
    public const string Cabecalho = "NOVA DEMANDA";

    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    public static string Numero(int numero) => string.Create(PtBr, $"#{numero}");

    /// <summary>Por que o alerta apareceu, com o horário de criação (ex.: "Ainda aguardando · criada em 19/10 às 14:32").</summary>
    public static string Situacao(AlertaDto alerta, TimeZoneInfo fuso)
    {
        var criada = TimeZoneInfo.ConvertTime(alerta.CriadaEm, fuso);
        var horario = criada.ToString("dd/MM 'às' HH:mm", PtBr);
        return alerta.Origem switch
        {
            OrigensDoAlerta.Devolucao => $"Devolvida à fila · criada em {horario}",
            OrigensDoAlerta.Repeticao => $"Ainda aguardando · criada em {horario}",
            OrigensDoAlerta.FimDoLembrar => $"Fim do \"Lembrar em 1 hora\" · criada em {horario}",
            _ => $"Criada em {horario}",
        };
    }

    public static string Solicitante(AlertaDto alerta) => $"Solicitante: {alerta.Solicitante}";

    public static string Empresa(AlertaDto alerta) => $"Empresa: {alerta.Empresa}";

    /// <summary>
    /// Onde atender e como falar com o solicitante (opcionais, desde 19/12/2026), numa linha: "Local: Sala 3 · Contato:
    /// ramal 214". Nulo se a demanda não tem nenhum dos dois.
    /// </summary>
    public static string? LocalEContato(AlertaDto alerta)
    {
        string[] partes =
        [
            .. string.IsNullOrWhiteSpace(alerta.Local) ? Array.Empty<string>() : [$"Local: {alerta.Local}"],
            .. string.IsNullOrWhiteSpace(alerta.Contato) ? Array.Empty<string>() : [$"Contato: {alerta.Contato}"],
        ];
        return partes.Length == 0 ? null : string.Join(" · ", partes);
    }

    /// <summary>A barra acima da fileira (ex.: "5 alertas abertos").</summary>
    public static string Abertos(int abertos) =>
        string.Create(PtBr, $"{abertos} {(abertos == 1 ? "alerta aberto" : "alertas abertos")}");

    /// <summary>A segunda linha da barra (ex.: "2 esperando espaço na tela"); nulo se todos cabem.</summary>
    public static string? NaEspera(int naEspera) =>
        naEspera <= 0 ? null : string.Create(PtBr, $"{naEspera} esperando espaço na tela");
}
