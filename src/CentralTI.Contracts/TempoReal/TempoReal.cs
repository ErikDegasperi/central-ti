namespace CentralTI.Contracts.TempoReal;

/// <summary>
/// Conexão em tempo real (SignalR) do app e do painel. Ela só <b>avisa</b>: o estado vem sempre da API, e o
/// cliente não chama nenhum método do servidor por ela. Exige a sessão (o mesmo cookie da API); o servidor recusa
/// conexões vindas de outra origem (cabeçalho Origin diferente do endereço do servidor).
/// </summary>
public static class RotasDeTempoReal
{
    public const string Hub = "/tempo-real";
}

/// <summary>Mensagens do servidor para os clientes (o nome a registrar no cliente SignalR).</summary>
public static class EventosDeTempoReal
{
    /// <summary><see cref="AlertaDto"/>, só para os atendentes destinatários.</summary>
    public const string Alerta = "Alerta";

    /// <summary><see cref="DemandaAlteradaDto"/>, para todos os conectados, a cada criação e transição.</summary>
    public const string DemandaAlterada = "DemandaAlterada";

    /// <summary><see cref="AlertaRespondidoDto"/>, para as conexões (os PCs) de quem respondeu ao alerta.</summary>
    public const string AlertaRespondido = "AlertaRespondido";

    /// <summary>
    /// <see cref="AtendenteOcupadoDto"/>, para as conexões (os PCs) de quem acabou de assumir: os outros pop-ups dele
    /// fecham, porque o atendente em atendimento não recebe alertas (ajuste de 26/10/2026).
    /// </summary>
    public const string AtendenteOcupado = "AtendenteOcupado";

    /// <summary>
    /// <see cref="NovaCobrancaDto"/>, para as conexões da recepção e do administrador, a cada demanda concluída
    /// (27/10/2026). O painel não mostra o aviso a quem concluiu.
    /// </summary>
    public const string NovaCobranca = "NovaCobranca";
}

/// <summary>Uma demanda concluída entrou em "A cobrar". Textos como texto puro (RN-06).</summary>
public sealed record NovaCobrancaDto(int Numero, string Titulo, string Empresa, decimal? Valor, int ConcluidaPorId, string ConcluidaPor);

/// <summary>Por que o alerta foi apresentado (<see cref="AlertaDto.Origem"/>).</summary>
public static class OrigensDoAlerta
{
    /// <summary>A demanda acabou de ser criada (entrou na fila).</summary>
    public const string Criacao = "Criacao";

    /// <summary>A demanda voltou à fila: todos são alertados, inclusive o técnico anterior.</summary>
    public const string Devolucao = "Devolucao";

    /// <summary>Ninguém assumiu: repetição a cada intervalo configurado.</summary>
    public const string Repeticao = "Repeticao";

    /// <summary>Terminou o "Lembrar em 1 hora" deste técnico, e a demanda continua aguardando.</summary>
    public const string FimDoLembrar = "FimDoLembrar";
}

/// <summary>
/// Uma apresentação do alerta de uma demanda aguardando atendimento (RN-32). Regras do cliente:
/// <list type="bullet">
/// <item>cada <see cref="Id"/> é apresentado no máximo uma vez (RN-47);</item>
/// <item>um pop-up por demanda: se o da mesma <see cref="Numero"/> já estiver aberto, ele vem para a frente e o som toca de novo (RN-24);</item>
/// <item>descarte o alerta se a sua <see cref="Versao"/> for menor que a do último <see cref="DemandaAlteradaDto"/> da mesma demanda: é uma repetição que cruzou com o aceite ou o cancelamento;</item>
/// <item>no painel web, o pop-up silencioso aparece só para <see cref="OrigensDoAlerta.Criacao"/> e <see cref="OrigensDoAlerta.Devolucao"/> (RN-41);</item>
/// <item>textos exibidos como texto puro (RN-06). Horário do servidor, em UTC.</item>
/// </list>
/// </summary>
/// <param name="Origem">Um dos valores de <see cref="OrigensDoAlerta"/>.</param>
/// <param name="InicioDaDescricao">Até 140 caracteres (com "…" quando cortada); nulo sem descrição.</param>
/// <param name="Local">Onde atender, se informado (desde 19/12/2026).</param>
/// <param name="Contato">Ramal ou telefone do solicitante, se informado (desde 19/12/2026).</param>
public sealed record AlertaDto(
    Guid Id,
    string Origem,
    int Numero,
    int Versao,
    string Titulo,
    string Solicitante,
    string Empresa,
    DateTimeOffset CriadaEm,
    string? InicioDaDescricao,
    string? Local = null,
    string? Contato = null);

/// <summary>
/// A demanda foi criada ou mudou de estado: o painel atualiza as listas (consultando a API). Com <see cref="Status"/>
/// diferente de "AguardandoAtendimento", os pop-ups dessa demanda se fecham (RN-23).
/// </summary>
public sealed record DemandaAlteradaDto(int Numero, int Versao, string Status);

/// <summary>O usuário respondeu ao alerta desta demanda em algum dos seus PCs: o pop-up dela se fecha nos outros (RN-50).</summary>
public sealed record AlertaRespondidoDto(int Numero);

/// <summary>
/// O usuário assumiu a demanda <see cref="Numero"/> (em algum PC ou no painel): os pop-ups das outras demandas fecham,
/// e ele volta a ser alertado na repetição seguinte depois de não ter mais nenhuma em atendimento.
/// </summary>
public sealed record AtendenteOcupadoDto(int Numero);
