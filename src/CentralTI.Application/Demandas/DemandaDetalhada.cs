using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Demandas;

/// <summary>Usuário citado numa demanda, com o nome atual (o nome no momento de cada ação fica no histórico).</summary>
public sealed record UsuarioResumo(int Id, string Nome);

/// <summary>A demanda como as telas a mostram. Valor e solução: só na concluída, se informados ao concluir.</summary>
public sealed record DemandaDetalhada(
    int Numero,
    string Titulo,
    string? Descricao,
    string Solicitante,
    string Empresa,
    StatusDemanda Status,
    UsuarioResumo CriadaPor,
    DateTimeOffset CriadaEm,
    UsuarioResumo? Responsavel,
    DateTimeOffset? AssumidaEm,
    UsuarioResumo? EncerradaPor,
    DateTimeOffset? EncerradaEm,
    int Versao,
    decimal? Valor = null,
    string? Solucao = null,
    EtapaDaCobranca? Cobranca = null,
    string? Local = null,
    string? Contato = null);

/// <summary>
/// Um campo corrigido (evento EDICAO): <see cref="Campo"/> é "titulo", "descricao", "solicitante", "empresa", "local"
/// ou "contato"; <see cref="De"/> e <see cref="Para"/>, os valores de antes e depois (nulo = vazio).
/// </summary>
public sealed record AlteracaoDeCampo(string Campo, string? De, string? Para);

/// <summary>As duas listas do painel (RN-38), cada uma por ordem de chegada.</summary>
public sealed record Fila(IReadOnlyList<DemandaDetalhada> Aguardando, IReadOnlyList<DemandaDetalhada> EmAtendimento);
