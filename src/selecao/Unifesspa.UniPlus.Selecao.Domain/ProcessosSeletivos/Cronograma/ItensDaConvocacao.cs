namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Os itens que uma fase declara publicar para convocar: os que não são preliminar nem definitivo. Na fase organizada em
/// chamadas, o ato que cumpre o item sai com a publicação da chamada, uma vez para cada chamada.
/// </summary>
public static class ItensDaConvocacao
{
    public static IReadOnlyList<ProdutoDaFase> DeclaradosPor(FaseCronograma fase)
    {
        ArgumentNullException.ThrowIfNull(fase);

        return [.. fase.Produtos.Where(static produto => produto.Papel is null)];
    }
}
