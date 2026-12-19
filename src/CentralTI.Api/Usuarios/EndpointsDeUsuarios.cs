using CentralTI.Api.Autenticacao;
using CentralTI.Api.Comum;
using CentralTI.Application.Comum;
using CentralTI.Application.Usuarios;
using CentralTI.Contracts.Usuarios;
using CentralTI.Domain.Entidades;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace CentralTI.Api.Usuarios;

/// <summary>Gestão de usuários (§2: só o administrador).</summary>
public static class EndpointsDeUsuarios
{
    public static IEndpointRouteBuilder MapearUsuarios(this IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup(RotasDeUsuarios.Base).RequireAuthorization(Politicas.Administrar);
        grupo.MapGet("", ListarAsync);
        grupo.MapGet("/{id:int}", ObterAsync);
        grupo.MapPost("", CriarAsync);
        grupo.MapPut("/{id:int}", AlterarAsync);
        grupo.MapPut("/{id:int}/senha", RedefinirSenhaAsync);
        grupo.MapPost("/{id:int}/desativar", DesativarAsync);
        grupo.MapPost("/{id:int}/reativar", ReativarAsync);
        return rotas;
    }

    private static async Task<IResult> ListarAsync(ServicoDeUsuarios usuarios, CancellationToken cancelamento) =>
        Results.Ok((await usuarios.ListarAsync(cancelamento)).Select(ParaDto));

    private static async Task<IResult> ObterAsync(int id, ServicoDeUsuarios usuarios, CancellationToken cancelamento) =>
        Respostas.De(await usuarios.ObterAsync(id, cancelamento), u => Results.Ok(ParaDto(u)));

    private static async Task<IResult> CriarAsync(
        PedidoDeNovoUsuario pedido, UsuarioDaSessao autor, ServicoDeUsuarios usuarios, CancellationToken cancelamento)
    {
        var dados = new NovoUsuario(
            pedido.Nome ?? "", pedido.Login ?? "", pedido.Senha ?? "", Respostas.LerPerfil(pedido.Perfil), pedido.AtendeDemandas);
        return Respostas.De(await usuarios.CriarAsync(dados, autor.ComoAutor(), cancelamento),
            u => Results.Created(RotasDeUsuarios.Usuario(u.Id), ParaDto(u)));
    }

    private static async Task<IResult> AlterarAsync(
        int id, PedidoDeAlteracaoDeUsuario pedido, UsuarioDaSessao autor, ServicoDeUsuarios usuarios, CancellationToken cancelamento)
    {
        var dados = new AlteracaoDeUsuario(
            pedido.Nome ?? "", pedido.Login ?? "", Respostas.LerPerfil(pedido.Perfil), pedido.AtendeDemandas);
        return Respostas.De(await usuarios.AlterarAsync(id, dados, autor.ComoAutor(), cancelamento),
            u => Results.Ok(ParaDto(u)));
    }

    private static async Task<IResult> RedefinirSenhaAsync(
        int id, PedidoDeNovaSenha pedido, UsuarioDaSessao autor, ServicoDeUsuarios usuarios,
        HttpContext http, CancellationToken cancelamento)
    {
        var resultado = await usuarios.RedefinirSenhaAsync(id, pedido.Senha ?? "", autor.ComoAutor(), cancelamento);
        if (resultado is Resultado<Usuario>.Sucesso { Valor: var usuario } && usuario.Id == autor.Id)
        {
            // A troca de senha encerra as sessões do usuário; a de quem trocou a própria senha continua.
            await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, PrincipalDoUsuario.Criar(usuario));
        }

        return Respostas.De(resultado, _ => Results.NoContent());
    }

    private static async Task<IResult> DesativarAsync(
        int id, UsuarioDaSessao autor, ServicoDeUsuarios usuarios, CancellationToken cancelamento) =>
        Respostas.De(await usuarios.DesativarAsync(id, autor.ComoAutor(), cancelamento), u => Results.Ok(ParaDto(u)));

    private static async Task<IResult> ReativarAsync(
        int id, UsuarioDaSessao autor, ServicoDeUsuarios usuarios, CancellationToken cancelamento) =>
        Respostas.De(await usuarios.ReativarAsync(id, autor.ComoAutor(), cancelamento), u => Results.Ok(ParaDto(u)));

    private static UsuarioDto ParaDto(Usuario usuario) => new(
        usuario.Id, usuario.Nome, usuario.Login, usuario.Perfil.ToString(), usuario.AtendeDemandas, usuario.Ativo, usuario.CriadoEm);
}
