namespace CentralTI.Domain.Entidades;

public class Demanda
{
    // Limites (especificação §3.1). O banco garante os mesmos limites.
    public const int TamanhoMinimoTitulo = 3;
    public const int TamanhoMaximoTitulo = 120;
    public const int TamanhoMinimoSolicitante = 2;
    public const int TamanhoMaximoSolicitante = 120;
    public const int TamanhoMinimoEmpresa = 2;
    public const int TamanhoMaximoEmpresa = 120;
    public const int TamanhoMaximoDescricao = 2000;

    /// <summary>Onde atender (sala, andar, setor), opcional (pedido do usuário em 19/12/2026).</summary>
    public const int TamanhoMaximoLocal = 120;

    /// <summary>Como falar com o solicitante (ramal ou telefone), opcional (pedido do usuário em 19/12/2026).</summary>
    public const int TamanhoMaximoContato = 60;

    /// <summary>Motivo opcional ao devolver à fila e ao cancelar (S15).</summary>
    public const int TamanhoMaximoMotivo = 500;

    /// <summary>"Como foi resolvido", opcional ao concluir (pedido do usuário em 26/10/2026).</summary>
    public const int TamanhoMaximoSolucao = 2000;

    /// <summary>O maior valor do chamado aceito, em reais (opcional ao concluir; até 2 casas decimais).</summary>
    public const decimal ValorMaximo = 9_999_999.99m;

    /// <summary>Identificador, exibido como o número da demanda ("#123").</summary>
    public int Id { get; set; }

    public required string Titulo { get; set; }

    public string? Descricao { get; set; }

    public required string Solicitante { get; set; }

    public required string Empresa { get; set; }

    /// <summary>Onde atender (opcional).</summary>
    public string? Local { get; set; }

    /// <summary>Ramal ou telefone do solicitante (opcional).</summary>
    public string? Contato { get; set; }

    public StatusDemanda Status { get; set; } = StatusDemanda.AguardandoAtendimento;

    public int? ResponsavelId { get; set; }

    public int CriadaPorId { get; set; }

    public DateTimeOffset CriadaEm { get; set; }

    public DateTimeOffset? AssumidaEm { get; set; }

    public DateTimeOffset? EncerradaEm { get; set; }

    public int? EncerradaPorId { get; set; }

    /// <summary>Valor do chamado em reais, informado ao concluir (opcional). Só a concluída tem.</summary>
    public decimal? Valor { get; set; }

    /// <summary>Como foi resolvido, informado ao concluir (opcional). Só a concluída tem.</summary>
    public string? Solucao { get; set; }

    /// <summary>A etapa da cobrança (desde 27/10/2026): só a concluída tem; começa em "A cobrar".</summary>
    public EtapaDaCobranca? Cobranca { get; set; }

    /// <summary>Quando o agendador deve repetir o alerta desta demanda (enquanto aguardando).</summary>
    public DateTimeOffset? ProximoAlertaEm { get; set; }

    /// <summary>
    /// Controle de concorrência (especificação §3.1): sobe a cada transição. Concluir, devolver e cancelar
    /// informam a versão que o usuário viu e só valem se ela ainda for a atual.
    /// </summary>
    public int Versao { get; set; } = 1;
}
