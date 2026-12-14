namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class PortariaDeDesignacao : EntityBase
{
    public const int NumeroMaximoDeCaracteres = 60;
    public Guid ProcessoSeletivoId { get; private set; }
    public string Numero { get; private set; } = null!;

    private PortariaDeDesignacao() { }

    public static PortariaDeDesignacao Criar(Guid processoSeletivoId, string numero)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        return new PortariaDeDesignacao { ProcessoSeletivoId = processoSeletivoId, Numero = NormalizarNumero(numero) };
    }

    public static string NormalizarNumero(string numero)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(numero);
        string normalizado = string.Join(' ', numero.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
        if (normalizado.Length > NumeroMaximoDeCaracteres || normalizado.Contains('\0', StringComparison.Ordinal))
        {
            throw new ArgumentException("O número da portaria deve ter até 60 caracteres válidos.", nameof(numero));
        }

        return normalizado;
    }
}
