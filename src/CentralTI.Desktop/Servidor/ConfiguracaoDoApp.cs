using System.IO;
using System.Text.Json;

namespace CentralTI.Desktop.Servidor;

/// <summary>
/// Configuração do app, no arquivo <see cref="NomeDoArquivo"/> ao lado do executável (o instalador grava o endereço
/// do servidor): <c>{ "servidor": "https://servidor-da-central" }</c>. Só HTTPS: os cookies da sessão são "Secure".
/// </summary>
public sealed record ConfiguracaoDoApp(Uri Servidor)
{
    public const string NomeDoArquivo = "centralti.json";

    /// <summary>Lê a configuração da pasta indicada; um problema vira <see cref="ConfiguracaoInvalidaException"/> com o que corrigir.</summary>
    public static ConfiguracaoDoApp Ler(string pasta)
    {
        var caminho = Path.Combine(pasta, NomeDoArquivo);
        if (!File.Exists(caminho))
        {
            throw new ConfiguracaoInvalidaException($"O arquivo de configuração {caminho} não foi encontrado. Reinstale o Central TI.");
        }

        ArquivoDeConfiguracao? arquivo;
        try
        {
            arquivo = JsonSerializer.Deserialize<ArquivoDeConfiguracao>(
                File.ReadAllText(caminho), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            throw new ConfiguracaoInvalidaException($"O arquivo {caminho} não está no formato esperado: {{ \"servidor\": \"https://...\" }}.");
        }

        return new ConfiguracaoDoApp(LerServidor(arquivo?.Servidor, caminho));
    }

    /// <summary>Endereço da demanda no painel web (RN-35). Sem sessão no navegador, o painel pede o login e volta para ela.</summary>
    public Uri EnderecoDaDemanda(int numero) => new(Servidor, $"/demandas/{numero}");

    private static Uri LerServidor(string? valor, string caminho)
    {
        if (!Uri.TryCreate(valor, UriKind.Absolute, out var endereco) || endereco.Scheme != Uri.UriSchemeHttps)
        {
            throw new ConfiguracaoInvalidaException(
                $"Endereço do servidor inválido em {caminho}: use o endereço completo, começando com https:// (ex.: https://servidor-da-central).");
        }

        // Só esquema, nome e porta: a API e o painel ficam na raiz do servidor.
        return new Uri(endereco.GetLeftPart(UriPartial.Authority));
    }

    private sealed record ArquivoDeConfiguracao(string? Servidor);
}

public sealed class ConfiguracaoInvalidaException(string mensagem) : Exception(mensagem);
