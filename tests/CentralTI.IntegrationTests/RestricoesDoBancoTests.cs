using CentralTI.Domain.Entidades;
using CentralTI.Infrastructure.Persistence;
using CentralTI.IntegrationTests.Infraestrutura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CentralTI.IntegrationTests;

/// <summary>
/// Tentam violar, num PostgreSQL real com as migrations aplicadas, cada regra que o banco deve garantir.
/// Cada tentativa precisa FALHAR com o código SQLSTATE e a restrição esperados.
/// Usa o banco migrado compartilhado: os dados de cada teste são isolados por um sufixo único.
/// </summary>
public sealed class RestricoesDoBancoTests(BancoDeTestes banco) : IAsyncLifetime
{
    // Códigos SQLSTATE do PostgreSQL.
    private const string Unicidade = "23505";
    private const string Check = "23514";
    private const string ChaveEstrangeira = "23503"; // referência a registro inexistente
    private const string Restricao = "23001";        // ON DELETE RESTRICT e gatilho do histórico

    private static readonly DateTimeOffset Agora = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    private readonly string _sufixo = Guid.NewGuid().ToString("N")[..10];
    private string _conexao = "";

    private static CancellationToken Cancelamento => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _conexao = await banco.BancoMigradoCompartilhadoAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    // ---------- Apoio ----------

    private CentralTIDbContext NovoContexto() =>
        new(new DbContextOptionsBuilder<CentralTIDbContext>().UseNpgsql(_conexao).Options);

    private string Login(string nome) => $"{nome}_{_sufixo}";

    private async Task<Usuario> CriarUsuarioAsync(
        string nome, PerfilUsuario perfil = PerfilUsuario.Tecnico, bool atendeDemandas = false)
    {
        await using var contexto = NovoContexto();
        var usuario = new Usuario
        {
            Nome = $"Usuário {nome}",
            Login = Login(nome),
            SenhaHash = "hash-de-teste",
            Perfil = perfil,
            AtendeDemandas = atendeDemandas,
            CriadoEm = Agora,
        };
        contexto.Add(usuario);
        await contexto.SaveChangesAsync(Cancelamento);
        return usuario;
    }

    private static Demanda NovaDemanda(int criadaPorId) => new()
    {
        Titulo = "Computador não conecta à rede",
        Solicitante = "João",
        Empresa = "Financeiro",
        CriadaPorId = criadaPorId,
        CriadaEm = Agora,
        ProximoAlertaEm = Agora.AddMinutes(5),
    };

    private async Task<int> CriarDemandaAsync()
    {
        var recepcao = await CriarUsuarioAsync($"rec{Guid.NewGuid():N}"[..12], PerfilUsuario.Recepcao);
        await using var contexto = NovoContexto();
        var demanda = NovaDemanda(recepcao.Id);
        contexto.Add(demanda);
        await contexto.SaveChangesAsync(Cancelamento);
        return demanda.Id;
    }

    private async Task<long> GravarEventoAsync(int demandaId, TipoEvento tipo = TipoEvento.Criacao, string? chave = null)
    {
        await using var contexto = NovoContexto();
        var evento = new HistoricoEvento
        {
            DemandaId = demandaId,
            Tipo = tipo,
            UsuarioNome = "Sistema",
            OcorridoEm = Agora,
            StatusNovo = StatusDemanda.AguardandoAtendimento,
            Dados = "{\"origem\":\"teste\"}",
            ChaveIdempotencia = chave,
        };
        contexto.Add(evento);
        await contexto.SaveChangesAsync(Cancelamento);
        return evento.Id;
    }

    /// <summary>Executa SQL direto pelo Npgsql (sem o tratamento de marcadores do EF Core).</summary>
    private async Task ExecutarSqlAsync(string sql)
    {
        await using var conexao = new NpgsqlConnection(_conexao);
        await conexao.OpenAsync(Cancelamento);
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync(Cancelamento);
    }

    private static PostgresException? ErroDoPostgres(Exception? erro)
    {
        for (var atual = erro; atual is not null; atual = atual.InnerException)
        {
            if (atual is PostgresException pg)
            {
                return pg;
            }
        }

        return null;
    }

    /// <summary>A ação precisa falhar no PostgreSQL com o SQLSTATE e a restrição informados.</summary>
    private static async Task AssertViolacaoAsync(string sqlState, string restricao, Func<Task> acao)
    {
        var erro = ErroDoPostgres(await Record.ExceptionAsync(acao));

        Assert.NotNull(erro);
        Assert.Equal(sqlState, erro.SqlState);
        Assert.Equal(restricao, erro.ConstraintName);
    }

    /// <summary>A ação precisa ser barrada pelo gatilho que torna o histórico somente acréscimo.</summary>
    private static async Task AssertHistoricoImutavelAsync(Func<Task> acao)
    {
        var erro = ErroDoPostgres(await Record.ExceptionAsync(acao));

        Assert.NotNull(erro);
        Assert.Equal(Restricao, erro.SqlState);
        Assert.Contains("somente acrescimo", erro.MessageText, StringComparison.Ordinal);
    }

    private async Task SalvarAsync(object entidade)
    {
        await using var contexto = NovoContexto();
        contexto.Add(entidade);
        await contexto.SaveChangesAsync(Cancelamento);
    }

    // ---------- Estrutura ----------

    [Fact]
    public async Task Migrations_criam_as_cinco_tabelas_e_o_valor_inicial_da_repeticao()
    {
        await using var contexto = NovoContexto();

        var tabelas = await contexto.Database
            .SqlQuery<string>($"select table_name as \"Value\" from information_schema.tables where table_schema = 'public' and table_name <> '__EFMigrationsHistory' order by 1")
            .ToListAsync(Cancelamento);
        var configuracao = await contexto.Set<Configuracao>().SingleAsync(Cancelamento);

        Assert.Equal(["alertas_tecnico", "configuracoes", "demandas", "historico_eventos", "usuarios"], tabelas);
        Assert.Equal(ChavesConfiguracao.IntervaloRepeticaoMinutos, configuracao.Chave);
        Assert.Equal("5", configuracao.Valor);
    }

    [Fact]
    public void Modelo_do_EF_Core_nao_tem_mudancas_pendentes_de_migration()
    {
        using var contexto = NovoContexto();

        Assert.False(contexto.Database.HasPendingModelChanges());
    }

    // ---------- Usuários ----------

    [Fact]
    public async Task Login_e_unico_sem_diferenciar_maiusculas_de_minusculas()
    {
        await CriarUsuarioAsync("Ana");

        await AssertViolacaoAsync(Unicidade, "ux_usuarios_login_minusculo", () => SalvarAsync(new Usuario
        {
            Nome = "Outra Ana", Login = Login("ana"), SenhaHash = "x", Perfil = PerfilUsuario.Tecnico, CriadoEm = Agora,
        }));
    }

    [Theory]
    [InlineData(PerfilUsuario.Tecnico)]
    [InlineData(PerfilUsuario.Recepcao)]
    public async Task Somente_o_administrador_pode_ter_atende_demandas_ligado(PerfilUsuario perfil)
    {
        await AssertViolacaoAsync(Check, "ck_usuarios_atende_so_administrador", () => SalvarAsync(new Usuario
        {
            Nome = "Fulano", Login = Login("fulano"), SenhaHash = "x", Perfil = perfil, AtendeDemandas = true, CriadoEm = Agora,
        }));
    }

    [Fact]
    public async Task Administrador_pode_atender_demandas_sem_perfil_separado()
    {
        var admin = await CriarUsuarioAsync("admin", PerfilUsuario.Administrador, atendeDemandas: true);

        await using var contexto = NovoContexto();
        var gravado = await contexto.Set<Usuario>().SingleAsync(u => u.Id == admin.Id, Cancelamento);
        Assert.Equal(PerfilUsuario.Administrador, gravado.Perfil);
        Assert.True(gravado.AtendeDemandas);
    }

    [Fact]
    public async Task Perfil_fora_da_lista_e_recusado()
    {
        await AssertViolacaoAsync(Check, "ck_usuarios_perfil", () => ExecutarSqlAsync(
            "insert into usuarios (nome, login, senha_hash, perfil, atende_demandas, ativo, criado_em) " +
            $"values ('Fulano', '{Login("gerente")}', 'x', 'Gerente', false, true, now())"));
    }

    // ---------- Demandas ----------

    [Fact]
    public async Task Demanda_aguardando_nao_pode_ter_responsavel()
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.ResponsavelId = tecnico.Id; // status continua AguardandoAtendimento

        await AssertViolacaoAsync(Check, "ck_demandas_responsavel", () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Versao_da_demanda_comeca_em_1(int versao)
    {
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Versao = versao;

        await AssertViolacaoAsync(Check, "ck_demandas_versao", () => SalvarAsync(demanda));
    }

    [Fact]
    public async Task Demanda_aguardando_exige_repeticao_prevista()
    {
        // RN-17: nenhuma demanda na fila fica sem alerta.
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.ProximoAlertaEm = null;

        await AssertViolacaoAsync(Check, "ck_demandas_proximo_alerta", () => SalvarAsync(demanda));
    }

    [Fact]
    public async Task Demanda_fora_da_fila_nao_tem_repeticao_prevista()
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = StatusDemanda.EmAtendimento;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora; // ProximoAlertaEm continua preenchido

        await AssertViolacaoAsync(Check, "ck_demandas_proximo_alerta", () => SalvarAsync(demanda));
    }

    [Fact]
    public async Task Demanda_em_atendimento_exige_responsavel_e_data_de_aceite()
    {
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = StatusDemanda.EmAtendimento; // sem responsável
        demanda.ProximoAlertaEm = null;

        await AssertViolacaoAsync(Check, "ck_demandas_responsavel", () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(StatusDemanda.Concluida)]
    [InlineData(StatusDemanda.Cancelada)]
    public async Task Estado_final_exige_data_e_autor_do_encerramento(StatusDemanda statusFinal)
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = statusFinal;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora; // sem EncerradaEm nem EncerradaPorId
        demanda.Cobranca = statusFinal == StatusDemanda.Concluida ? EtapaDaCobranca.ACobrar : null;

        await AssertViolacaoAsync(Check, "ck_demandas_encerramento", () => SalvarAsync(demanda));
    }

    [Fact]
    public async Task Demanda_em_atendimento_nao_pode_ter_data_de_encerramento()
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = StatusDemanda.EmAtendimento;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora;
        demanda.EncerradaEm = Agora;
        demanda.EncerradaPorId = recepcao.Id;

        await AssertViolacaoAsync(Check, "ck_demandas_encerramento", () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData("ab", "João", "Financeiro", "ck_demandas_titulo")]                    // título curto
    [InlineData("   ", "João", "Financeiro", "ck_demandas_titulo")]                   // título só com espaços
    [InlineData("Computador não conecta", "J", "Financeiro", "ck_demandas_solicitante")]
    [InlineData("Computador não conecta", "João", " ", "ck_demandas_empresa")]    // empresa em branco
    public async Task Campos_obrigatorios_da_demanda_respeitam_tamanho_minimo(
        string titulo, string solicitante, string empresa, string restricaoEsperada)
    {
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Titulo = titulo;
        demanda.Solicitante = solicitante;
        demanda.Empresa = empresa;

        await AssertViolacaoAsync(Check, restricaoEsperada, () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(" ", null, "ck_demandas_local")]                       // local só com espaços (vazio é nulo)
    [InlineData(null, "", "ck_demandas_contato")]                      // contato vazio
    public async Task Local_e_contato_ou_sao_nulos_ou_tem_texto(string? local, string? contato, string restricaoEsperada)
    {
        // Pedido do usuário em 19/12/2026: opcionais, mas nunca texto em branco.
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Local = local;
        demanda.Contato = contato;

        await AssertViolacaoAsync(Check, restricaoEsperada, () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(10.0, null, "ck_demandas_conclusao")]   // aguardando com valor
    [InlineData(null, "Trocado", "ck_demandas_conclusao")] // aguardando com solução
    public async Task Valor_e_solucao_so_na_demanda_concluida(double? valor, string? solucao, string restricaoEsperada)
    {
        // Ajuste de 26/10/2026: são informados ao concluir.
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Valor = (decimal?)valor;
        demanda.Solucao = solucao;

        await AssertViolacaoAsync(Check, restricaoEsperada, () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(-0.01, "Trocado", "ck_demandas_valor")]
    [InlineData(10_000_000.0, "Trocado", "ck_demandas_valor")]
    [InlineData(10.0, "   ", "ck_demandas_solucao")]
    public async Task Valor_negativo_ou_alto_demais_e_solucao_em_branco_sao_recusados(
        double valor, string solucao, string restricaoEsperada)
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = StatusDemanda.Concluida;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora;
        demanda.EncerradaEm = Agora;
        demanda.EncerradaPorId = recepcao.Id;
        demanda.Valor = (decimal)valor;
        demanda.Solucao = solucao;
        demanda.Cobranca = EtapaDaCobranca.ACobrar;

        await AssertViolacaoAsync(Check, restricaoEsperada, () => SalvarAsync(demanda));
    }

    [Theory]
    [InlineData(StatusDemanda.Concluida, null)]
    [InlineData(StatusDemanda.Cancelada, EtapaDaCobranca.ACobrar)]
    public async Task Toda_concluida_tem_a_etapa_da_cobranca_e_so_ela(StatusDemanda status, EtapaDaCobranca? cobranca)
    {
        // Cobrança (27/10/2026): a concluída entra em "A cobrar"; nenhuma outra tem cobrança.
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        var demanda = NovaDemanda(recepcao.Id);
        demanda.Status = status;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora;
        demanda.EncerradaEm = Agora;
        demanda.EncerradaPorId = recepcao.Id;
        demanda.Cobranca = cobranca;

        await AssertViolacaoAsync(Check, "ck_demandas_cobranca", () => SalvarAsync(demanda));
    }

    [Fact]
    public async Task Autor_inexistente_e_recusado_pela_chave_estrangeira()
    {
        await AssertViolacaoAsync(ChaveEstrangeira, "FK_demandas_usuarios_criada_por_id",
            () => SalvarAsync(NovaDemanda(criadaPorId: 999_999_999)));
    }

    [Fact]
    public async Task Usuario_com_demanda_nao_pode_ser_excluido()
    {
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);
        await SalvarAsync(NovaDemanda(recepcao.Id));

        // ON DELETE RESTRICT: o PostgreSQL responde 23001 (restrict_violation).
        await AssertViolacaoAsync(Restricao, "FK_demandas_usuarios_criada_por_id",
            () => ExecutarSqlAsync($"delete from usuarios where id = {recepcao.Id}"));
    }

    [Fact]
    public async Task Ciclo_completo_valido_e_aceito_incluindo_a_devolucao_a_fila()
    {
        var tecnico = await CriarUsuarioAsync("t1");
        var recepcao = await CriarUsuarioAsync("r1", PerfilUsuario.Recepcao);

        await using var contexto = NovoContexto();
        var demanda = NovaDemanda(recepcao.Id);
        contexto.Add(demanda);
        await contexto.SaveChangesAsync(Cancelamento);
        Assert.True(demanda.Id > 0);

        // Assumir
        demanda.Status = StatusDemanda.EmAtendimento;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora.AddMinutes(1);
        await contexto.SaveChangesAsync(Cancelamento);

        // Devolver à fila (recepção/administrador): sem responsável e sem data de aceite
        demanda.Status = StatusDemanda.AguardandoAtendimento;
        demanda.ProximoAlertaEm = Agora.AddMinutes(15);
        demanda.ResponsavelId = null;
        demanda.AssumidaEm = null;
        await contexto.SaveChangesAsync(Cancelamento);

        // Assumir de novo e concluir
        demanda.Status = StatusDemanda.EmAtendimento;
        demanda.ProximoAlertaEm = null;
        demanda.ResponsavelId = tecnico.Id;
        demanda.AssumidaEm = Agora.AddMinutes(10);
        await contexto.SaveChangesAsync(Cancelamento);

        demanda.Status = StatusDemanda.Concluida;
        demanda.ProximoAlertaEm = null;
        demanda.EncerradaEm = Agora.AddMinutes(30);
        demanda.EncerradaPorId = recepcao.Id;
        demanda.Cobranca = EtapaDaCobranca.ACobrar;
        await contexto.SaveChangesAsync(Cancelamento);

        await using var leitura = NovoContexto();
        var gravada = await leitura.Set<Demanda>().SingleAsync(d => d.Id == demanda.Id, Cancelamento);
        Assert.Equal(StatusDemanda.Concluida, gravada.Status);
        Assert.Equal(recepcao.Id, gravada.EncerradaPorId);
    }

    // ---------- Histórico ----------

    [Fact]
    public async Task Evento_de_historico_pode_ser_acrescentado_e_o_codigo_do_tipo_e_gravado_como_ACEITE()
    {
        var id = await GravarEventoAsync(await CriarDemandaAsync(), TipoEvento.Aceite);

        await using var contexto = NovoContexto();
        var codigo = await contexto.Database
            .SqlQuery<string>($"select tipo as \"Value\" from historico_eventos where id = {id}")
            .SingleAsync(Cancelamento);
        var lido = await contexto.Set<HistoricoEvento>().SingleAsync(e => e.Id == id, Cancelamento);

        Assert.Equal("ACEITE", codigo);
        Assert.Equal(TipoEvento.Aceite, lido.Tipo);
    }

    [Fact]
    public async Task Historico_recusa_UPDATE()
    {
        var id = await GravarEventoAsync(await CriarDemandaAsync());

        await AssertHistoricoImutavelAsync(() =>
            ExecutarSqlAsync($"update historico_eventos set usuario_nome = 'Outro' where id = {id}"));
    }

    [Fact]
    public async Task Historico_recusa_DELETE()
    {
        var id = await GravarEventoAsync(await CriarDemandaAsync());

        await AssertHistoricoImutavelAsync(() =>
            ExecutarSqlAsync($"delete from historico_eventos where id = {id}"));
    }

    [Fact]
    public async Task Historico_recusa_TRUNCATE()
    {
        await GravarEventoAsync(await CriarDemandaAsync());

        await AssertHistoricoImutavelAsync(() => ExecutarSqlAsync("truncate table historico_eventos"));
    }

    [Fact]
    public async Task Historico_recusa_alteracao_feita_pelo_EF_Core()
    {
        var id = await GravarEventoAsync(await CriarDemandaAsync());

        await AssertHistoricoImutavelAsync(async () =>
        {
            await using var contexto = NovoContexto();
            var evento = await contexto.Set<HistoricoEvento>().SingleAsync(e => e.Id == id, Cancelamento);
            evento.UsuarioNome = "Adulterado";
            await contexto.SaveChangesAsync(Cancelamento);
        });

        await using var leitura = NovoContexto();
        var preservado = await leitura.Set<HistoricoEvento>().SingleAsync(e => e.Id == id, Cancelamento);
        Assert.Equal("Sistema", preservado.UsuarioNome);
    }

    [Fact]
    public async Task Chave_de_idempotencia_repetida_e_recusada_mas_eventos_sem_chave_podem_repetir()
    {
        var demandaId = await CriarDemandaAsync();
        var chave = $"acao-{_sufixo}";
        await GravarEventoAsync(demandaId, chave: chave);
        await GravarEventoAsync(demandaId);
        await GravarEventoAsync(demandaId); // sem chave: vários permitidos

        await AssertViolacaoAsync(Unicidade, "IX_historico_eventos_chave_idempotencia",
            () => GravarEventoAsync(demandaId, TipoEvento.Aceite, chave));
    }

    [Fact]
    public async Task Evento_recusa_tipo_desconhecido()
    {
        var demandaId = await CriarDemandaAsync();

        await AssertViolacaoAsync(Check, "ck_historico_tipo", () => ExecutarSqlAsync(
            "insert into historico_eventos (demanda_id, tipo, usuario_nome, ocorrido_em, dados) " +
            $"values ({demandaId}, 'INVENTADO', 'Sistema', now(), '{{}}')"));
    }

    [Fact]
    public async Task Evento_recusa_dados_que_nao_sejam_objeto_json()
    {
        var demandaId = await CriarDemandaAsync();

        await AssertViolacaoAsync(Check, "ck_historico_dados", () => ExecutarSqlAsync(
            "insert into historico_eventos (demanda_id, tipo, usuario_nome, ocorrido_em, dados) " +
            $"values ({demandaId}, 'ACEITE', 'Sistema', now(), '[1,2]')"));
    }

    // ---------- Alertas ----------

    [Fact]
    public async Task Alerta_de_lembrar_e_unico_por_demanda_e_tecnico()
    {
        var demandaId = await CriarDemandaAsync();
        var tecnico = await CriarUsuarioAsync("t1");
        await SalvarAsync(new AlertaTecnico { DemandaId = demandaId, TecnicoId = tecnico.Id, LembrarAte = Agora.AddHours(1) });

        await AssertViolacaoAsync(Unicidade, "PK_alertas_tecnico", () => SalvarAsync(
            new AlertaTecnico { DemandaId = demandaId, TecnicoId = tecnico.Id, LembrarAte = Agora.AddHours(2) }));
    }
}
