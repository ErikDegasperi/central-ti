using System.Diagnostics;
using CentralTI.Application.Comum;
using CentralTI.Domain.Entidades;

namespace CentralTI.Api.Comum;

/// <summary>Traduz os resultados dos casos de uso em respostas HTTP (erros em ProblemDetails).</summary>
public static class Respostas
{
    public static IResult De<T>(Resultado<T> resultado, Func<T, IResult> sucesso) => resultado switch
    {
        Resultado<T>.Sucesso ok => sucesso(ok.Valor),
        Resultado<T>.Invalido invalido => Invalido(invalido.Erros),
        Resultado<T>.NaoEncontrado naoEncontrado => Results.Problem(
            title: "Não encontrado", detail: naoEncontrado.Mensagem, statusCode: StatusCodes.Status404NotFound),
        Resultado<T>.Conflito conflito => Results.Problem(
            title: "Operação recusada", detail: conflito.Mensagem, statusCode: StatusCodes.Status409Conflict),
        Resultado<T>.Proibido proibido => Results.Problem(
            title: "Sem permissão", detail: proibido.Mensagem, statusCode: StatusCodes.Status403Forbidden),
        _ => throw new UnreachableException($"Resultado desconhecido: {resultado.GetType().Name}."),
    };

    /// <summary>400 com a mensagem de cada campo (RN-05).</summary>
    public static IResult Invalido(IReadOnlyDictionary<string, string[]> erros) =>
        Results.ValidationProblem(new Dictionary<string, string[]>(erros), title: "Dados inválidos.");

    /// <summary>Lê o perfil pelo nome exato ("Recepcao", "Tecnico", "Administrador"); qualquer outro valor é nulo.</summary>
    public static PerfilUsuario? LerPerfil(string? texto) =>
        Enum.GetNames<PerfilUsuario>().Contains(texto, StringComparer.Ordinal)
            ? Enum.Parse<PerfilUsuario>(texto!)
            : null;
}
