namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um item do edital apontado como descumprido num parecer desfavorável sobre a classificação.</summary>
public sealed class ItemDescumpridoDoParecer
{
    public Guid ParecerId { get; private init; }

    /// <summary>A partir de 1, na ordem em que a banca informou os itens.</summary>
    public int Ordem { get; private init; }

    public string Item { get; private init; } = null!;

    private ItemDescumpridoDoParecer()
    {
    }

    internal static ItemDescumpridoDoParecer Registrar(ParecerDaClassificacao parecer, int ordem, string item)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        return new() { ParecerId = parecer.Id, Ordem = ordem, Item = item };
    }
}
