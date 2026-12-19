using System.Security.Cryptography;
using System.Text;
using CentralTI.Domain.Entidades;

namespace CentralTI.Application.Autenticacao;

/// <summary>
/// Valor guardado na sessão que muda quando a senha do usuário muda: assim, trocar a senha encerra
/// as sessões já abertas. É derivado do hash da senha (o próprio hash nunca vai para o cookie).
/// </summary>
public static class CarimboDeSessao
{
    public static string De(Usuario usuario) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(usuario.SenhaHash)));
}
