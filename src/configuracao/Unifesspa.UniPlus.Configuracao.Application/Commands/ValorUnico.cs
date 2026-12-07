namespace Unifesspa.UniPlus.Configuracao.Application.Commands;

using Unifesspa.UniPlus.Kernel.Results;

internal sealed record ValorUnico(
    FieldError SeRepetido, string? Informado, string? Gravado, Func<string, Task<bool>> ExisteEmOutroRegistro);
