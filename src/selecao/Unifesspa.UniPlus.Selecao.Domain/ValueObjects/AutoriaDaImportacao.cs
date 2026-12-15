namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record AutoriaDaImportacao
{
    public AutoriaDaImportacao(string importadoPor, string? importadoPorNome, DateTimeOffset importadoEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(importadoPor);
        ImportadoPor = importadoPor;
        ImportadoPorNome = importadoPorNome;
        ImportadoEm = importadoEm;
    }

    public string ImportadoPor { get; }
    public string? ImportadoPorNome { get; }
    public DateTimeOffset ImportadoEm { get; }
}
