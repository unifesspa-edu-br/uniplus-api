namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Kernel.Results;

internal sealed record ValorUnico(
    FieldError SeRepetido, string? Informado, string? Gravado, Func<string, Task<bool>> ExisteEmOutroRegistro)
{
    public async Task<bool> RepeteOutroRegistroAsync() =>
        Informado is not null
        && !string.Equals(Informado, Gravado, StringComparison.Ordinal)
        && await ExisteEmOutroRegistro(Informado).ConfigureAwait(false);
}
