namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

public sealed class PortariaDeDesignacao : EntityBase
{
    public const int NumeroMaximoDeCaracteres = 60;
    public Guid ProcessoSeletivoId { get; private set; }
    public string Numero { get; private set; } = null!;

    private PortariaDeDesignacao() { }

    public static Result<PortariaDeDesignacao> Criar(Guid processoSeletivoId, string? numero)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        Result<string> normalizado = NormalizarNumero(numero);
        return normalizado.IsFailure
            ? Result<PortariaDeDesignacao>.Failure(normalizado.Error!)
            : Result<PortariaDeDesignacao>.Success(new PortariaDeDesignacao { ProcessoSeletivoId = processoSeletivoId, Numero = normalizado.Value! });
    }

    public static Result<string> NormalizarNumero(string? numero)
    {
        string normalizado = string.Join(' ', (numero ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        return normalizado.Length is 0 or > NumeroMaximoDeCaracteres || normalizado.Contains('\0', StringComparison.Ordinal)
            ? Result<string>.Failure(ComposicaoDaBancaErrors.PortariaInvalida())
            : Result<string>.Success(normalizado);
    }
}
