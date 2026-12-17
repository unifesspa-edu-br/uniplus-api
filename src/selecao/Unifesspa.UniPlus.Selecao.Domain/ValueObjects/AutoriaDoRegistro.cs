namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record AutoriaDoRegistro
{
    public AutoriaDoRegistro(string registradoPor, string? registradoPorNome, DateTimeOffset registradoEm)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(registradoPor);
        RegistradoPor = registradoPor;
        RegistradoPorNome = string.IsNullOrWhiteSpace(registradoPorNome) ? null : registradoPorNome.Trim();
        RegistradoEm = registradoEm;
    }

    public string RegistradoPor { get; }
    public string? RegistradoPorNome { get; }
    public DateTimeOffset RegistradoEm { get; }
}
