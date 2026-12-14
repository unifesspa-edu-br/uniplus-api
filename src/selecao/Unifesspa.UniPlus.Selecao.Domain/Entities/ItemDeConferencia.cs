namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item que a banca de conferência verifica, na posição em que a declaração o lista. A chave identifica o item dentro da banca
/// e mantém a mesma linha ao editar o texto ou reordenar.
/// </summary>
public sealed class ItemDeConferencia
{
    /// <summary>O tamanho máximo do texto do item.</summary>
    public const int TextoMaxLength = 500;

    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public string Texto { get; private set; } = string.Empty;

    /// <summary>Posição do item na lista da banca, a partir de 1.</summary>
    public int Posicao { get; private set; }

    private ItemDeConferencia() { }

    public static ItemDeConferencia Criar(ChaveLocal chave, string texto, int posicao)
    {
        ArgumentException.ThrowIfNullOrEmpty(chave.Valor, nameof(chave));
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        if (texto.Length > TextoMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(texto), texto.Length, "O texto do item de conferência excede o tamanho máximo.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        return new() { Id = Guid.NewGuid(), Chave = chave, Texto = texto, Posicao = posicao };
    }

    /// <summary>Assume a declaração que substitui este item: a mesma chave continua sendo a mesma linha.</summary>
    internal void Assumir(ItemDeConferencia declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);

        Texto = declarado.Texto;
        Posicao = declarado.Posicao;
    }
}
