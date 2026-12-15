namespace Unifesspa.UniPlus.Configuracao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.ValueObjects;

public sealed class ItemDaListaDeConferencia
{
    private readonly List<ComparacaoDoItemDeConferencia> _condicoes = [];
    public Guid Id { get; private init; }
    public ChaveLocal Chave { get; private init; }
    public string Texto { get; private set; } = string.Empty;
    public int Posicao { get; private set; }
    public bool CondicoesDeclaradas { get; private set; }
    public IReadOnlyCollection<ComparacaoDoItemDeConferencia> Condicoes => [.. _condicoes.OrderBy(static condicao => condicao.Alternativa).ThenBy(static condicao => condicao.Posicao)];
    public PredicadoDnf? Predicado => CondicoesDeclaradas ? CondicoesDoItemDeConferencia.Reconstruir(_condicoes) : null;

    private ItemDaListaDeConferencia() { }

    internal static ItemDaListaDeConferencia Criar(ChaveLocal chave, string texto, int posicao, PredicadoDnf? condicoes)
    {
        ItemDaListaDeConferencia item = new() { Id = Guid.CreateVersion7(), Chave = chave, Texto = texto, Posicao = posicao, CondicoesDeclaradas = condicoes is not null };
        if (condicoes is not null) item._condicoes.AddRange(CondicoesDoItemDeConferencia.Criar(condicoes));
        return item;
    }

    internal void Assumir(ItemDaListaDeConferencia declarado)
    {
        Texto = declarado.Texto;
        Posicao = declarado.Posicao;
        CondicoesDeclaradas = declarado.CondicoesDeclaradas;
        CondicoesDoItemDeConferencia.Assumir(_condicoes, declarado.Condicoes);
    }
}
