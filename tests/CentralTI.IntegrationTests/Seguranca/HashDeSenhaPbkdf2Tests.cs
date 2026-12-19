using CentralTI.Infrastructure.Seguranca;

namespace CentralTI.IntegrationTests.Seguranca;

/// <summary>Hash de senha (sem banco). Cada hash custa 600.000 iterações: os testes geram poucos.</summary>
public sealed class HashDeSenhaPbkdf2Tests
{
    private static readonly HashDeSenhaPbkdf2 Hash = new();
    private static readonly Lazy<string> HashConhecido = new(() => Hash.Gerar("Senha Correta 1"));

    [Fact]
    public void Senha_correta_confere_e_qualquer_diferenca_nao()
    {
        Assert.True(Hash.Verificar("Senha Correta 1", HashConhecido.Value));
        Assert.False(Hash.Verificar("senha correta 1", HashConhecido.Value));
        Assert.False(Hash.Verificar("Senha Correta 1 ", HashConhecido.Value));
        Assert.False(Hash.Verificar("", HashConhecido.Value));
    }

    [Fact]
    public void Formato_guarda_algoritmo_iteracoes_e_sal_e_nao_contem_a_senha()
    {
        var partes = HashConhecido.Value.Split('$');

        Assert.Equal(4, partes.Length);
        Assert.Equal("pbkdf2-sha256", partes[0]);
        Assert.Equal("600000", partes[1]);
        Assert.Equal(16, Convert.FromBase64String(partes[2]).Length);
        Assert.Equal(32, Convert.FromBase64String(partes[3]).Length);
        Assert.DoesNotContain("Senha Correta", HashConhecido.Value, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_mesma_senha_gera_hashes_diferentes_por_causa_do_sal()
    {
        var outro = Hash.Gerar("Senha Correta 1");

        Assert.NotEqual(HashConhecido.Value, outro);
        Assert.True(Hash.Verificar("Senha Correta 1", outro));
    }

    [Fact]
    public void Hash_adulterado_nao_confere()
    {
        var partes = HashConhecido.Value.Split('$');
        var bytes = Convert.FromBase64String(partes[3]);
        bytes[0] ^= 0x01;
        var adulterado = string.Join('$', partes[0], partes[1], partes[2], Convert.ToBase64String(bytes));

        Assert.False(Hash.Verificar("Senha Correta 1", adulterado));
    }

    [Theory]
    [InlineData("")]
    [InlineData("hash-de-teste")]
    [InlineData("md5$600000$AAAA$AAAA")]
    [InlineData("pbkdf2-sha256$abc$AAAAAAAAAAAAAAAAAAAAAA==$AAAA")]
    [InlineData("pbkdf2-sha256$0$AAAAAAAAAAAAAAAAAAAAAA==$AAAA")]
    [InlineData("pbkdf2-sha256$1000$nao-e-base64$AAAA")]
    [InlineData("pbkdf2-sha256$1000$$AAAA")]
    [InlineData("pbkdf2-sha256$1000$AAAA$AAAA$extra")]
    public void Hash_malformado_devolve_falso_sem_excecao(string malformado) =>
        Assert.False(Hash.Verificar("qualquer", malformado));

    [Fact]
    public void Hash_ficticio_e_valido_e_nao_confere_com_senhas_comuns()
    {
        Assert.StartsWith("pbkdf2-sha256$600000$", Hash.HashFicticio, StringComparison.Ordinal);
        Assert.False(Hash.Verificar("", Hash.HashFicticio));
        Assert.False(Hash.Verificar("12345678", Hash.HashFicticio));
    }
}
