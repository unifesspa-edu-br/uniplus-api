namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Ordenacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item que a banca de conferência verifica, na posição em que a declaração o lista. A chave identifica o item dentro da banca
/// e mantém a mesma linha ao editar o texto ou reordenar.
/// </summary>
public sealed class ItemDeConferencia
{
    private readonly List<ComparacaoDoItemDeConferencia> _condicoes = [];

    public bool CondicoesDeclaradas { get; private set; }

    public IReadOnlyCollection<ComparacaoDoItemDeConferencia> Condicoes => [.. OrdemDaConfiguracao.CondicoesDoItemDeConferencia(_condicoes)];

    public PredicadoDnf? Predicado => CondicoesDeclaradas ? CondicoesDoItemDeConferencia.Reconstruir(_condicoes) : null;

    /// <summary>O tamanho máximo do texto do item.</summary>
    public const int TextoMaxLength = TextoDoItemDeConferencia.ComprimentoMaximo;

    public Guid Id { get; private init; }

    public ChaveLocal Chave { get; private init; }

    public string Texto { get; private set; } = string.Empty;

    /// <summary>Posição do item na lista da banca, a partir de 1.</summary>
    public int Posicao { get; private set; }

    private ItemDeConferencia() { }

    public static ItemDeConferencia Criar(ChaveLocal chave, string texto, int posicao, PredicadoDnf? condicoes = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(chave.Valor, nameof(chave));
        ArgumentException.ThrowIfNullOrWhiteSpace(texto);
        if (!TextoDoItemDeConferencia.DentroDoLimite(texto))
        {
            throw new ArgumentOutOfRangeException(nameof(texto), texto.Length, "O texto do item de conferência excede o tamanho máximo.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        ItemDeConferencia item = new() { Id = Guid.CreateVersion7(), Chave = chave, Texto = texto, Posicao = posicao, CondicoesDeclaradas = condicoes is not null };
        if (condicoes is not null) item._condicoes.AddRange(CondicoesDoItemDeConferencia.Criar(condicoes));
        return item;
    }

    /// <summary>Assume a declaração que substitui este item: a mesma chave continua sendo a mesma linha.</summary>
    internal void Assumir(ItemDeConferencia declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);

        Texto = declarado.Texto;
        Posicao = declarado.Posicao;
        CondicoesDeclaradas = declarado.CondicoesDeclaradas;
        CondicoesDoItemDeConferencia.Assumir(_condicoes, declarado.Condicoes);
    }
}
