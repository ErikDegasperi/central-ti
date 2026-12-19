using CentralTI.Application.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;

namespace CentralTI.Application.Alertas;

/// <summary>Por que o alerta foi apresentado.</summary>
public enum OrigemDoAlerta
{
    Criacao,
    Devolucao,
    Repeticao,
    FimDoLembrar,
}

/// <summary>Respostas ao alerta, além de Assumir (RN-18 a RN-20).</summary>
public enum RespostaAoAlerta
{
    NaoPegar,
    LembrarEm1Hora,
}

/// <summary>O que o pop-up mostra de uma demanda aguardando (RN-32).</summary>
public sealed record DemandaParaAlerta(
    int Numero, int Versao, string Titulo, string Solicitante, string Empresa, DateTimeOffset CriadaEm, string? Descricao,
    string? Local = null, string? Contato = null)
{
    public static DemandaParaAlerta De(DemandaDetalhada d) =>
        new(d.Numero, d.Versao, d.Titulo, d.Solicitante, d.Empresa, d.CriadaEm, d.Descricao, d.Local, d.Contato);
}

/// <summary>
/// Uma apresentação do alerta, com identificador único (RN-47). A <see cref="Versao"/> é a da demanda no momento do
/// envio: o cliente descarta um alerta mais antigo que a última mudança da demanda que ele recebeu.
/// </summary>
public sealed record AlertaDeDemanda(
    Guid Id,
    OrigemDoAlerta Origem,
    int Numero,
    int Versao,
    string Titulo,
    string Solicitante,
    string Empresa,
    DateTimeOffset CriadaEm,
    string? InicioDaDescricao,
    string? Local = null,
    string? Contato = null)
{
    public static AlertaDeDemanda Novo(DemandaParaAlerta demanda, OrigemDoAlerta origem) => new(
        Guid.NewGuid(),
        origem,
        demanda.Numero,
        demanda.Versao,
        demanda.Titulo,
        demanda.Solicitante,
        demanda.Empresa,
        demanda.CriadaEm,
        RegrasDeAlerta.InicioDaDescricao(demanda.Descricao),
        demanda.Local,
        demanda.Contato);
}

/// <summary>Uma demanda aguardando cuja repetição venceu.</summary>
public sealed record RepeticaoVencida(DemandaParaAlerta Demanda, DateTimeOffset Prevista);

/// <summary>Um "Lembrar em 1 hora" que venceu, com a demanda como está agora.</summary>
public sealed record LembreteVencido(
    int TecnicoId, DateTimeOffset LembrarAte, DemandaParaAlerta Demanda, StatusDemanda Status, DateTimeOffset? ProximoAlertaEm);
