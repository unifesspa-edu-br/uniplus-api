namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// As bancas a que uma convocação vai, ou que não há como defini-las. O motivo não é informado, porque diria algo das
/// respostas da pessoa.
/// </summary>
public sealed record DestinoDaConvocacao
{
    private DestinoDaConvocacao(bool definido, IReadOnlyList<Guid> bancas)
    {
        Definido = definido;
        Bancas = bancas;
    }

    /// <summary>Nenhuma banca atende a convocação em algum lugar por que ela passa, ou a inscrição não permite saber.</summary>
    public static DestinoDaConvocacao SemBanca { get; } = new(false, []);

    /// <summary>Se as bancas da convocação puderam ser definidas.</summary>
    public bool Definido { get; }

    /// <summary>
    /// As bancas, uma por grupo de bancas do mesmo tipo em cada lugar por que a pessoa passa. Vazia num destino definido, a
    /// convocação não passa por nenhum lugar com banca que avalie.
    /// </summary>
    public IReadOnlyList<Guid> Bancas { get; }

    public static DestinoDaConvocacao Para(IReadOnlyList<Guid> bancas)
    {
        ArgumentNullException.ThrowIfNull(bancas);

        return new(true, bancas);
    }
}
