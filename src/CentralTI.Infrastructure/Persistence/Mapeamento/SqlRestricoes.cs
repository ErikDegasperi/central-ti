namespace CentralTI.Infrastructure.Persistence.Mapeamento;

internal static class SqlRestricoes
{
    public static string Lista<T>() where T : struct, Enum =>
        Lista(Enum.GetNames<T>());

    public static string Lista(IEnumerable<string> valores) =>
        string.Join(", ", valores.Select(v => $"'{v}'"));
}
