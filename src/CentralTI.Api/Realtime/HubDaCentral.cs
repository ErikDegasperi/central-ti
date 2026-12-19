using CentralTI.Api.Autenticacao;
using CentralTI.Application.Autenticacao;
using CentralTI.Domain.Regras;
using Microsoft.AspNetCore.SignalR;

namespace CentralTI.Api.Realtime;

/// <summary>
/// Conexão em tempo real do app e do painel. Só avisa (alertas e mudanças); o cliente não chama nenhum método
/// por ela: toda ação passa pela API, com sessão, anti-CSRF e as regras do servidor. Exige sessão (todos os perfis).
/// </summary>
public sealed class HubDaCentral(RegistroDeConexoes registro, ServicoDeAutenticacao autenticacao) : Hub
{
    /// <summary>As conexões de quem cobra (recepção e administrador): recebem o aviso de nova cobrança.</summary>
    public const string GrupoDaCobranca = "cobranca";

    public override async Task OnConnectedAsync()
    {
        var usuario = PrincipalDoUsuario.Ler(Context.User!);
        var carimbo = PrincipalDoUsuario.Carimbo(Context.User!);
        if (usuario is null || carimbo is null)
        {
            Context.Abort();
            return;
        }

        registro.Adicionar(usuario.Id, Context);

        // A sessão foi conferida no início desta requisição. Conferida de novo depois de registrar a conexão:
        // uma desativação gravada nesse meio-tempo, ou é vista aqui, ou já encontra a conexão registrada e a derruba.
        if (await autenticacao.ValidarSessaoAsync(usuario.Id, carimbo, Context.ConnectionAborted) is not { } atual)
        {
            Context.Abort();
            return;
        }

        // Pelo perfil de agora (do banco); uma mudança de perfil vale a partir da próxima conexão.
        if (Permissoes.PodeCobrar(atual.Perfil))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GrupoDaCobranca, Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        registro.Remover(Context);
        return base.OnDisconnectedAsync(exception);
    }
}
