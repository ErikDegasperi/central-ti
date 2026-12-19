using System.Globalization;
using CentralTI.Application.Demandas;
using CentralTI.Application.Portas;
using CentralTI.Domain.Entidades;
using Microsoft.EntityFrameworkCore;

namespace CentralTI.Infrastructure.Persistence.Consultas;

internal sealed class ConsultasDeDemandas(CentralTIDbContext banco) : IConsultasDeDemandas
{
    public Task<DemandaDetalhada?> ObterAsync(int numero, CancellationToken cancelamento) =>
        Detalhar(banco.Set<Demanda>().Where(d => d.Id == numero)).SingleOrDefaultAsync(cancelamento);

    public async Task<IReadOnlyList<DemandaDetalhada>> EmAbertoAsync(CancellationToken cancelamento)
    {
        var emAberto = await Detalhar(banco.Set<Demanda>().Where(d =>
                d.Status == StatusDemanda.AguardandoAtendimento || d.Status == StatusDemanda.EmAtendimento))
            .ToListAsync(cancelamento);

        // Ordem de chegada. Ordenada aqui: o EF não traduz a ordenação depois da projeção (e as listas são curtas).
        return emAberto.OrderBy(d => d.CriadaEm).ThenBy(d => d.Numero).ToList();
    }

    public async Task<(int Total, decimal SomaDoValor, IReadOnlyList<DemandaDetalhada> Demandas)> EncerradasAsync(
        FiltroDeEncerradas filtro, int pular, int quantidade, CancellationToken cancelamento)
    {
        var encerradas = Encerradas();
        if (filtro.De is { } de)
        {
            var inicio = de.ToUniversalTime(); // o Npgsql só aceita horários em UTC
            encerradas = encerradas.Where(d => d.EncerradaEm >= inicio);
        }

        if (filtro.Ate is { } ate)
        {
            var fim = ate.ToUniversalTime();
            encerradas = encerradas.Where(d => d.EncerradaEm < fim);
        }

        if (filtro.Status is { } status)
        {
            encerradas = encerradas.Where(d => d.Status == status);
        }

        if (filtro.Cobranca is { } cobranca)
        {
            encerradas = encerradas.Where(d => d.Cobranca == cobranca);
        }

        if (filtro.ResponsavelId is { } responsavel)
        {
            encerradas = encerradas.Where(d => d.ResponsavelId == responsavel);
        }

        if (filtro.Solicitante is { } solicitante)
        {
            var trecho = Contem(solicitante);
            encerradas = encerradas.Where(d => EF.Functions.ILike(d.Solicitante, trecho, Escape));
        }

        if (filtro.Busca is { } busca)
        {
            var trecho = Contem(busca);
            encerradas = encerradas.Where(d =>
                EF.Functions.ILike(d.Titulo, trecho, Escape)
                || (d.Descricao != null && EF.Functions.ILike(d.Descricao, trecho, Escape))
                || EF.Functions.ILike(d.Solicitante, trecho, Escape)
                || EF.Functions.ILike(d.Empresa, trecho, Escape)
                || (d.Local != null && EF.Functions.ILike(d.Local, trecho, Escape))
                || (d.Contato != null && EF.Functions.ILike(d.Contato, trecho, Escape))
                || (d.Solucao != null && EF.Functions.ILike(d.Solucao, trecho, Escape)));
        }

        var total = await encerradas.CountAsync(cancelamento);
        var soma = await encerradas.SumAsync(d => d.Valor ?? 0, cancelamento);

        // A página primeiro (ordenada e cortada no banco), e só depois os nomes: o EF não garante a ordem depois das
        // junções da projeção, então ela é refeita aqui pela posição de cada número.
        var numeros = await encerradas
            .OrderByDescending(d => d.EncerradaEm).ThenByDescending(d => d.Id)
            .Skip(pular).Take(quantidade)
            .Select(d => d.Id)
            .ToListAsync(cancelamento);
        var posicao = numeros.Select((numero, indice) => (numero, indice)).ToDictionary(p => p.numero, p => p.indice);
        var pagina = await Detalhar(banco.Set<Demanda>().Where(d => numeros.Contains(d.Id))).ToListAsync(cancelamento);
        return (total, soma, pagina.OrderBy(d => posicao[d.Numero]).ToList());
    }

    public async Task<IReadOnlyList<UsuarioResumo>> ResponsaveisDeEncerradasAsync(CancellationToken cancelamento)
    {
        var responsaveis = Encerradas().Where(d => d.ResponsavelId != null).Select(d => d.ResponsavelId!.Value);
        var usuarios = await banco.Set<Usuario>().AsNoTracking()
            .Where(u => responsaveis.Contains(u.Id))
            .Select(u => new UsuarioResumo(u.Id, u.Nome))
            .ToListAsync(cancelamento);
        return usuarios.OrderBy(u => u.Nome, PorNome).ToList();
    }

    public async Task<IReadOnlyList<HistoricoEvento>?> HistoricoAsync(int numero, CancellationToken cancelamento)
    {
        // A demanda nunca é excluída (RN-55): se existe agora, continua existindo na leitura dos eventos.
        if (!await banco.Set<Demanda>().AnyAsync(d => d.Id == numero, cancelamento))
        {
            return null;
        }

        // Ordem de gravação, e não do horário: as transições de uma demanda se enfileiram no bloqueio da linha,
        // então o id segue a ordem real dos fatos, mesmo se o relógio do servidor for acertado para trás.
        return await banco.Set<HistoricoEvento>().AsNoTracking()
            .Where(e => e.DemandaId == numero)
            .OrderBy(e => e.Id)
            .ToListAsync(cancelamento);
    }

    private IQueryable<Demanda> Encerradas() => banco.Set<Demanda>().AsNoTracking()
        .Where(d => d.Status == StatusDemanda.Concluida || d.Status == StatusDemanda.Cancelada);

    /// <summary>O trecho procurado em qualquer parte do texto, com os curingas do LIKE tratados como texto.</summary>
    private static string Contem(string trecho) =>
        "%" + trecho.Replace(Escape, Escape + Escape).Replace("%", Escape + "%").Replace("_", Escape + "_") + "%";

    private const string Escape = "\\";

    private static readonly StringComparer PorNome =
        StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), CompareOptions.IgnoreCase);

    /// <summary>
    /// Acrescenta os nomes de quem criou, do responsável e de quem encerrou (uma consulta só).
    /// Filtre antes: o EF não traduz filtros aplicados depois da projeção.
    /// </summary>
    private IQueryable<DemandaDetalhada> Detalhar(IQueryable<Demanda> demandas)
    {
        var usuarios = banco.Set<Usuario>().AsNoTracking();
        return
            from d in demandas.AsNoTracking()
            join criador in usuarios on d.CriadaPorId equals criador.Id
            join r in usuarios on d.ResponsavelId equals (int?)r.Id into responsaveis
            from responsavel in responsaveis.DefaultIfEmpty()
            join e in usuarios on d.EncerradaPorId equals (int?)e.Id into encerradores
            from encerrador in encerradores.DefaultIfEmpty()
            select new DemandaDetalhada(
                d.Id,
                d.Titulo,
                d.Descricao,
                d.Solicitante,
                d.Empresa,
                d.Status,
                new UsuarioResumo(criador.Id, criador.Nome),
                d.CriadaEm,
                responsavel == null ? null : new UsuarioResumo(responsavel.Id, responsavel.Nome),
                d.AssumidaEm,
                encerrador == null ? null : new UsuarioResumo(encerrador.Id, encerrador.Nome),
                d.EncerradaEm,
                d.Versao,
                d.Valor,
                d.Solucao,
                d.Cobranca,
                d.Local,
                d.Contato);
    }
}
