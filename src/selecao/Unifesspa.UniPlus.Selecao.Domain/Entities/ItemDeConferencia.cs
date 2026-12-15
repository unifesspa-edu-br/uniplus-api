namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um item que a banca de conferência verifica, na posição em que a declaração o lista. A chave identifica o item dentro da banca
/// e mantém a mesma linha ao editar o texto ou reordenar.
/// </summary>
public sealed class ItemDeConferencia
{
    private readonly List<CondicaoDoItemDaBanca> _condicoes = [];

    public bool CondicoesDeclaradas { get; private set; }

    public IReadOnlyCollection<CondicaoDoItemDaBanca> Condicoes => _condicoes.AsReadOnly();

    public PredicadoDnf? Predicado => CondicoesDeclaradas ? CondicaoDoItemDaBanca.Reconstruir(_condicoes) : null;

    /// <summary>O tamanho máximo do texto do item.</summary>
    public const int TextoMaxLength = 500;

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
        if (texto.Length > TextoMaxLength)
        {
            throw new ArgumentOutOfRangeException(nameof(texto), texto.Length, "O texto do item de conferência excede o tamanho máximo.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(posicao, 1);

        ItemDeConferencia item = new() { Id = Guid.CreateVersion7(), Chave = chave, Texto = texto, Posicao = posicao, CondicoesDeclaradas = condicoes is not null };
        if (condicoes is not null) item.AdicionarCondicoes(condicoes);
        return item;
    }

    /// <summary>Assume a declaração que substitui este item: a mesma chave continua sendo a mesma linha.</summary>
    internal void Assumir(ItemDeConferencia declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);

        Texto = declarado.Texto;
        Posicao = declarado.Posicao;
        CondicoesDeclaradas = declarado.CondicoesDeclaradas;
        List<CondicaoDoItemDaBanca> mantidas = [.. declarado.Condicoes.Select(Reaproveitar)];
        _condicoes.Clear();
        _condicoes.AddRange(mantidas);
    }

    private void AdicionarCondicoes(PredicadoDnf predicado)
    {
        for (int alternativa = 0; alternativa < predicado.Clausulas.Count; alternativa++)
        {
            IReadOnlyList<CondicaoDnf> comparacoes = predicado.Clausulas[alternativa].Condicoes;
            for (int posicao = 0; posicao < comparacoes.Count; posicao++)
            {
                _condicoes.Add(CondicaoDoItemDaBanca.Criar(alternativa + 1, posicao + 1, comparacoes[posicao]));
            }
        }
    }

    private CondicaoDoItemDaBanca Reaproveitar(CondicaoDoItemDaBanca declarada)
    {
        CondicaoDoItemDaBanca? existente = _condicoes.Find(c => c.Alternativa == declarada.Alternativa && c.Posicao == declarada.Posicao);
        if (existente is null) return declarada;
        existente.Assumir(declarada);
        return existente;
    }
}
