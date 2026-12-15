namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Um operando de lista, na ordem declarada para a comparação.</summary>
public sealed class ValorDaCondicaoDoItem
{
    public Guid Id { get; private init; }
    public int Posicao { get; private init; }
    public string Texto { get; private set; } = string.Empty;

    private ValorDaCondicaoDoItem() { }

    internal static ValorDaCondicaoDoItem Criar(int posicao, string texto)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        return new() { Id = Guid.CreateVersion7(), Posicao = posicao, Texto = texto };
    }

    internal void Assumir(ValorDaCondicaoDoItem declarado) => Texto = declarado.Texto;
}
