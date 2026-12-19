using System.Net;
using CentralTI.Contracts.Demandas;
using CentralTI.Domain.Entidades;
using CentralTI.IntegrationTests.Infraestrutura;

namespace CentralTI.IntegrationTests.Demandas;

/// <summary>
/// Ajuste pedido pelo usuário em 26/10/2026: ao concluir, o valor do chamado (R$) e como foi resolvido, os dois
/// opcionais. Ficam na demanda e no evento CONCLUSAO (a linha do tempo mostra o que foi informado naquele momento).
/// </summary>
public sealed class ValorESolucaoTests(BancoDeTestes banco) : IAsyncLifetime
{
    private string _conexao = "";
    private FabricaApi _fabrica = null!;

    public async ValueTask InitializeAsync()
    {
        _conexao = await banco.BancoMigradoCompartilhadoAsync();
        _fabrica = new FabricaApi(_conexao);
    }

    public ValueTask DisposeAsync() => _fabrica.DisposeAsync();

    [Fact]
    public async Task Concluir_com_valor_e_solucao_grava_na_demanda_e_no_evento()
    {
        using var tecnico = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, tecnico.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Usuario.Id);

        var concluida = await ConcluirAsync(tecnico, numero, new PedidoDeConclusao(1, Valor: 150.50m, Solucao: "  Toner trocado.  "));

        Assert.Equal(("Concluida", 150.50m, "Toner trocado."), (concluida.Status, concluida.Valor, concluida.Solucao));
        var lida = await DemandasDeTeste.LerAsync(_conexao, numero);
        Assert.Equal((150.50m, "Toner trocado."), (lida.Valor, lida.Solucao));
        using var historico = await tecnico.Cliente.GetAsync(RotasDeDemandas.Historico(numero));
        var conclusao = Assert.Single(await ClienteDaApi.LerAsync<List<EventoDaDemandaDto>>(historico), e => e.Tipo == "CONCLUSAO");
        Assert.Equal((150.50m, "Toner trocado."), (conclusao.Valor, conclusao.Solucao));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(null, "   ")] // só espaços: sem solução
    [InlineData(0.0, null)] // valor zero é um valor
    public async Task Valor_e_solucao_sao_opcionais(double? valor, string? solucao)
    {
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Id);

        var concluida = await ConcluirAsync(recepcao, numero, new PedidoDeConclusao(1, Valor: (decimal?)valor, Solucao: solucao));

        Assert.Equal(("Concluida", (decimal?)valor, (string?)null), (concluida.Status, concluida.Valor, concluida.Solucao));
    }

    [Theory]
    [InlineData(-0.01, null, "valor", "O valor não pode ser negativo.")]
    [InlineData(10_000_000.0, null, "valor", "O valor máximo é R$ 9.999.999,99.")]
    [InlineData(10.005, null, "valor", "Use no máximo 2 casas decimais (centavos).")]
    [InlineData(null, "x2001", "solucao", "Como foi resolvido: no máximo 2.000 caracteres.")]
    public async Task Valor_ou_solucao_invalidos_respondem_400_no_campo_e_nada_muda(
        double? valor, string? solucao, string campo, string mensagem)
    {
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Id);
        var texto = solucao == "x2001" ? new string('x', 2001) : solucao;

        using var resposta = await recepcao.Cliente.PostarAsync(
            RotasDeDemandas.Concluir(numero), new PedidoDeConclusao(1, Valor: (decimal?)valor, Solucao: texto));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains($"\"{campo}\"", corpo);
        Assert.Contains(mensagem, corpo);
        Assert.Equal(StatusDemanda.EmAtendimento, (await DemandasDeTeste.LerAsync(_conexao, numero)).Status);
    }

    [Fact]
    public async Task Repetida_com_a_mesma_chave_e_outro_valor_vale_a_primeira()
    {
        // RN-14: a mesma conclusão reenviada não regrava nada, nem o valor.
        using var recepcao = await ClienteDaApi.EntrarComoNovoAsync(_fabrica, _conexao, PerfilUsuario.Recepcao);
        var tecnico = await UsuariosDeTeste.CriarAsync(_conexao, PerfilUsuario.Tecnico);
        var numero = await DemandasDeTeste.CriarAsync(_conexao, recepcao.Usuario.Id, StatusDemanda.EmAtendimento, tecnico.Id);
        var chave = Guid.NewGuid().ToString();

        await ConcluirAsync(recepcao, numero, new PedidoDeConclusao(1, chave, 80m, "Primeira"));
        var repetida = await ConcluirAsync(recepcao, numero, new PedidoDeConclusao(1, chave, 999m, "Segunda"));

        Assert.Equal((80m, "Primeira"), (repetida.Valor, repetida.Solucao));
        Assert.Single(await DemandasDeTeste.EventosAsync(_conexao, numero), e => e.Tipo == TipoEvento.Conclusao);
    }

    private static async Task<DemandaDto> ConcluirAsync(SessaoDeTeste sessao, int numero, PedidoDeConclusao pedido)
    {
        using var resposta = await sessao.Cliente.PostarAsync(RotasDeDemandas.Concluir(numero), pedido);
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return await ClienteDaApi.LerAsync<DemandaDto>(resposta);
    }
}
