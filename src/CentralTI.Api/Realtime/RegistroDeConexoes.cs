using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;

namespace CentralTI.Api.Realtime;

/// <summary>As conexões abertas e de quem são, para derrubar as de um usuário desativado ou com a senha trocada.</summary>
public sealed class RegistroDeConexoes
{
    private readonly ConcurrentDictionary<string, (int UsuarioId, HubCallerContext Contexto)> _conexoes = new(StringComparer.Ordinal);

    public void Adicionar(int usuarioId, HubCallerContext contexto) => _conexoes[contexto.ConnectionId] = (usuarioId, contexto);

    public void Remover(HubCallerContext contexto) => _conexoes.TryRemove(contexto.ConnectionId, out _);

    /// <summary>Derruba todas as conexões do usuário; devolve quantas eram.</summary>
    public int Encerrar(int usuarioId)
    {
        var encerradas = 0;
        foreach (var (_, (dono, contexto)) in _conexoes)
        {
            if (dono == usuarioId)
            {
                contexto.Abort();
                encerradas++;
            }
        }

        return encerradas;
    }
}
