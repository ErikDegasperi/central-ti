using CentralTI.Domain.Entidades;
using CentralTI.Domain.Regras;

namespace CentralTI.Domain.Tests;

/// <summary>Matriz da especificação §2, perfil por perfil (o administrador com e sem "Atende demandas").</summary>
public class PermissoesTests
{
    private const PerfilUsuario Recepcao = PerfilUsuario.Recepcao;
    private const PerfilUsuario Tecnico = PerfilUsuario.Tecnico;
    private const PerfilUsuario Administrador = PerfilUsuario.Administrador;

    [Theory]
    [InlineData(Recepcao, false, false)]
    [InlineData(Tecnico, false, true)]
    [InlineData(Administrador, false, false)]
    [InlineData(Administrador, true, true)]
    public void Atendente_e_o_tecnico_ou_o_administrador_que_atende_e_nunca_a_recepcao(
        PerfilUsuario perfil, bool atendeDemandas, bool esperado) =>
        Assert.Equal(esperado, Permissoes.EhAtendente(perfil, atendeDemandas));

    [Theory]
    [InlineData(Recepcao, true)]
    [InlineData(Tecnico, false)]
    [InlineData(Administrador, true)]
    public void Criar_demanda_so_recepcao_e_administrador(PerfilUsuario perfil, bool esperado) =>
        Assert.Equal(esperado, Permissoes.PodeCriarDemanda(perfil));

    [Theory]
    [InlineData(Recepcao, true)]
    [InlineData(Tecnico, false)]
    [InlineData(Administrador, true)]
    public void Devolver_e_cancelar_so_recepcao_e_administrador(PerfilUsuario perfil, bool esperado) =>
        Assert.Equal(esperado, Permissoes.PodeDevolverOuCancelar(perfil));

    [Theory]
    [InlineData(Recepcao, true)]
    [InlineData(Tecnico, false)]
    [InlineData(Administrador, true)]
    public void Corrigir_a_demanda_so_recepcao_e_administrador(PerfilUsuario perfil, bool esperado) =>
        Assert.Equal(esperado, Permissoes.PodeEditar(perfil));

    [Theory]
    [InlineData(Recepcao, false)]
    [InlineData(Tecnico, false)]
    [InlineData(Administrador, true)]
    public void Administrar_so_administrador(PerfilUsuario perfil, bool esperado) =>
        Assert.Equal(esperado, Permissoes.PodeAdministrar(perfil));

    [Theory]
    [InlineData(Tecnico, 10, 10, true)]       // o responsável conclui
    [InlineData(Tecnico, 10, 20, false)]      // outro técnico não
    [InlineData(Tecnico, 10, null, false)]
    [InlineData(Recepcao, 30, 10, true)]      // a recepção conclui qualquer uma
    [InlineData(Administrador, 40, 10, true)] // o administrador também
    public void Concluir_responsavel_recepcao_ou_administrador(
        PerfilUsuario perfil, int usuarioId, int? responsavelId, bool esperado) =>
        Assert.Equal(esperado, Permissoes.PodeConcluir(perfil, usuarioId, responsavelId));
}
