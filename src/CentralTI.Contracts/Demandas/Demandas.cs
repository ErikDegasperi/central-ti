namespace CentralTI.Contracts.Demandas;

/// <summary>
/// Rotas de demandas. Não existe transferir, atribuir, reabrir nem excluir (§2); corrigir os dados existe desde 19/12/2026.
/// Toda ação aceita uma <c>chaveIdempotencia</c> (até 100 caracteres, ex.: um GUID novo por clique): se a mesma
/// ação for reenviada com a mesma chave, ela é aplicada uma vez e a resposta se repete (RN-14).
/// </summary>
public static class RotasDeDemandas
{
    public const string Base = "/api/demandas";

    /// <summary>GET: as duas listas do painel (Aguardando atendimento e Em atendimento).</summary>
    public const string Fila = Base + "/fila";

    /// <summary>
    /// GET <see cref="PaginaDeEncerradasDto"/> (todos os perfis): a consulta de encerradas (RN-43). Parâmetros, todos
    /// opcionais: <c>de</c> e <c>ate</c> (horários ISO 8601 com fuso; o período do encerramento inclui o início e
    /// exclui o fim), <c>status</c> ("Concluida" ou "Cancelada"), <c>responsavel</c> (id), <c>solicitante</c> e
    /// <c>busca</c> (trechos, sem diferenciar maiúsculas) e <c>pagina</c> (a partir de 1).
    /// </summary>
    public const string Encerradas = Base + "/encerradas";

    /// <summary>GET: quem já foi responsável por alguma demanda encerrada (o filtro de responsável da consulta).</summary>
    public const string ResponsaveisDeEncerradas = Encerradas + "/responsaveis";

    public static string Demanda(int numero) => $"{Base}/{numero}";

    public static string Assumir(int numero) => $"{Base}/{numero}/assumir";

    public static string Concluir(int numero) => $"{Base}/{numero}/concluir";

    public static string Devolver(int numero) => $"{Base}/{numero}/devolver";

    public static string Cancelar(int numero) => $"{Base}/{numero}/cancelar";

    /// <summary>
    /// POST <see cref="PedidoDeEdicao"/> (recepção e administrador): corrige os dados da demanda aguardando ou em
    /// atendimento (19/12/2026). Não gera alerta novo.
    /// </summary>
    public static string Editar(int numero) => $"{Base}/{numero}/editar";

    /// <summary>
    /// POST <see cref="PedidoDeCobranca"/> (recepção e administrador): muda a etapa da cobrança da concluída (27/10/2026).
    /// </summary>
    public static string Cobranca(int numero) => $"{Base}/{numero}/cobranca";

    /// <summary>Resposta ao alerta (atendentes): registra a recusa; os alertas continuam (RN-18).</summary>
    public static string NaoPegar(int numero) => $"{Base}/{numero}/nao-pegar";

    /// <summary>Resposta ao alerta (atendentes): suspende os alertas desta demanda só para quem pediu, por 60 minutos (RN-20).</summary>
    public static string LembrarEm1Hora(int numero) => $"{Base}/{numero}/lembrar-em-1-hora";

    /// <summary>GET: a linha do tempo da demanda (todos os perfis). Eventos não são alterados nem apagados.</summary>
    public static string Historico(int numero) => $"{Base}/{numero}/historico";

    /// <summary>
    /// GET <see cref="AcaoRegistradaDto"/>: a ação que o próprio usuário enviou nesta demanda com esta chave foi
    /// registrada? 404 se não foi (ou se a chave é de outro usuário). Para conferir o resultado de uma ação que ficou
    /// sem resposta, sem reenviá-la (RN-48).
    /// </summary>
    public static string Acao(int numero, string chaveIdempotencia) =>
        $"{Base}/{numero}/acoes/{Uri.EscapeDataString(chaveIdempotencia)}";
}

/// <param name="Tipo">O código do evento (ACEITE, NAO_PEGAR, LEMBRAR_1H...).</param>
/// <param name="OcorridoEm">Horário do servidor, em UTC.</param>
public sealed record AcaoRegistradaDto(string Tipo, DateTimeOffset OcorridoEm);

/// <summary>
/// Descrição, <see cref="Local"/> (onde atender, até 120 caracteres) e <see cref="Contato"/> (ramal ou telefone, até 60)
/// opcionais. Não existe prioridade (RN-25).
/// </summary>
public sealed record PedidoDeNovaDemanda(
    string? Titulo, string? Descricao, string? Solicitante, string? Empresa, string? ChaveIdempotencia = null,
    string? Local = null, string? Contato = null);

/// <summary>
/// A correção substitui todos os dados de uma vez, com as regras da abertura: o opcional que não vier fica vazio.
/// <see cref="Versao"/>: a da demanda que o usuário está vendo (obrigatória). Sem nenhuma mudança: 409.
/// </summary>
public sealed record PedidoDeEdicao(
    int? Versao, string? Titulo, string? Descricao, string? Solicitante, string? Empresa, string? Local, string? Contato,
    string? ChaveIdempotencia = null);

/// <summary>Um campo corrigido: "titulo", "descricao", "solicitante", "empresa", "local" ou "contato"; nulo = vazio.</summary>
public sealed record AlteracaoDto(string Campo, string? De, string? Para);

/// <summary>Corpo opcional de POST .../assumir.</summary>
public sealed record PedidoDeAssumir(string? ChaveIdempotencia = null);

/// <summary>
/// Corpo opcional de POST .../nao-pegar e .../lembrar-em-1-hora. Só vale enquanto a demanda
/// estiver aguardando; depois, 409 "Esta demanda não está mais disponível." (RN-26). A resposta não muda o estado
/// nem a versão da demanda.
/// </summary>
public sealed record PedidoDeRespostaAoAlerta(string? ChaveIdempotencia = null);

/// <summary>
/// <see cref="Versao"/>: a da demanda que o usuário está vendo (obrigatória). <see cref="Valor"/> (em reais, de 0 a
/// 9.999.999,99, até 2 casas) e <see cref="Solucao"/> ("como foi resolvido", até 2.000 caracteres): opcionais.
/// </summary>
public sealed record PedidoDeConclusao(
    int? Versao, string? ChaveIdempotencia = null, decimal? Valor = null, string? Solucao = null);

/// <summary><see cref="Versao"/>: a da demanda que o usuário está vendo (obrigatória). Motivo opcional, até 500 caracteres.</summary>
public sealed record PedidoDeDevolucao(int? Versao, string? Motivo = null, string? ChaveIdempotencia = null);

/// <summary><see cref="Versao"/>: a da demanda que o usuário está vendo (obrigatória). Motivo opcional, até 500 caracteres.</summary>
public sealed record PedidoDeCancelamento(int? Versao, string? Motivo = null, string? ChaveIdempotencia = null);

/// <summary>
/// <see cref="Etapa"/>: "ACobrar" ou "CobrancaRealizada". <see cref="Versao"/>: a da demanda que o
/// usuário está vendo (obrigatória).
/// </summary>
public sealed record PedidoDeCobranca(int? Versao, string? Etapa, string? ChaveIdempotencia = null);

public sealed record UsuarioResumoDto(int Id, string Nome);

/// <summary>
/// Uma página da consulta de encerradas, das mais recentes para as mais antigas, o total encontrado e a soma dos
/// valores informados ao concluir (de todas as encontradas).
/// </summary>
public sealed record PaginaDeEncerradasDto(
    int Total, decimal SomaDoValor, int Pagina, int PorPagina, IReadOnlyList<DemandaDto> Demandas);

/// <summary>
/// <see cref="Numero"/> é exibido como "#123". <see cref="Status"/>: "AguardandoAtendimento", "EmAtendimento",
/// "Concluida" ou "Cancelada". <see cref="Versao"/> sobe a cada transição e acompanha os pedidos de concluir,
/// devolver e cancelar. Textos devem ser exibidos como texto puro (RN-06). Horários do servidor, em UTC.
/// </summary>
public sealed record DemandaDto(
    int Numero,
    string Titulo,
    string? Descricao,
    string Solicitante,
    string Empresa,
    string Status,
    UsuarioResumoDto CriadaPor,
    DateTimeOffset CriadaEm,
    UsuarioResumoDto? Responsavel,
    DateTimeOffset? AssumidaEm,
    UsuarioResumoDto? EncerradaPor,
    DateTimeOffset? EncerradaEm,
    int Versao,
    decimal? Valor = null,
    string? Solucao = null,
    string? Cobranca = null,
    string? Local = null,
    string? Contato = null);

/// <summary>
/// As duas listas do painel (RN-38), cada uma por ordem de chegada. <see cref="Agora"/> é o horário do servidor na
/// resposta (desde 19/12/2026): o painel mede há quanto tempo cada demanda espera pelo relógio do servidor, não pelo
/// do PC, que pode estar errado (RN-07).
/// </summary>
public sealed record FilaDto(IReadOnlyList<DemandaDto> Aguardando, IReadOnlyList<DemandaDto> EmAtendimento, DateTimeOffset? Agora = null);

/// <summary>
/// Quem fez a ação, com o nome e o perfil daquele momento (podem ter mudado depois). <see cref="Id"/> e
/// <see cref="Perfil"/> ("Recepcao", "Tecnico" ou "Administrador") são nulos quando o autor é o sistema.
/// </summary>
public sealed record AutorDoEventoDto(int? Id, string Nome, string? Perfil);

/// <summary>
/// Um evento da linha do tempo, que vem na ordem em que os fatos aconteceram. <see cref="Tipo"/>: CRIACAO,
/// ACEITE, NAO_PEGAR, LEMBRAR_1H, DEVOLUCAO, CONCLUSAO, CANCELAMENTO, COBRANCA ou EDICAO (e NAO_CONSIGO_PEGAR, nos eventos de antes de 26/10/2026).
/// <see cref="StatusAnterior"/> e <see cref="StatusNovo"/> usam os valores de <see cref="DemandaDto.Status"/>.
/// <see cref="OcorridoEm"/>: horário do servidor, em UTC.
/// </summary>
/// <param name="Motivo">Na devolução e no cancelamento, se informado. Exibir como texto puro (RN-06).</param>
/// <param name="TecnicoAnterior">Na devolução: quem era o responsável.</param>
/// <param name="Responsavel">Na conclusão e no cancelamento: quem era o responsável (no cancelamento, se havia).</param>
/// <param name="LembrarAte">No LEMBRAR_1H: até quando os alertas ficam suspensos para o autor (horário do servidor, UTC).</param>
/// <param name="Alteracoes">Na EDICAO: os campos corrigidos, com o antes e o depois. Exibir como texto puro (RN-06).</param>
public sealed record EventoDaDemandaDto(
    long Id,
    string Tipo,
    DateTimeOffset OcorridoEm,
    AutorDoEventoDto Autor,
    string? StatusAnterior,
    string? StatusNovo,
    string? Motivo,
    UsuarioResumoDto? TecnicoAnterior,
    UsuarioResumoDto? Responsavel,
    DateTimeOffset? LembrarAte = null,
    decimal? Valor = null,
    string? Solucao = null,
    string? Cobranca = null,
    IReadOnlyList<AlteracaoDto>? Alteracoes = null);
