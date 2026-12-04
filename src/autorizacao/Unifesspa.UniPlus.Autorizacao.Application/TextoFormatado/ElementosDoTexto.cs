namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

using Markdig.Extensions.Alerts;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal readonly record struct ElementoDoTexto(MarkdownObject Objeto, int ProfundidadeDaLista);

internal static class ElementosDoTexto
{
    public static IEnumerable<ElementoDoTexto> Percorrer(MarkdownDocument documento)
    {
        var pilha = new Stack<ElementoDoTexto>();
        pilha.Push(new ElementoDoTexto(documento, 0));
        while (pilha.TryPop(out ElementoDoTexto atual))
        {
            int profundidade = atual.ProfundidadeDaLista + (atual.Objeto is ListBlock ? 1 : 0);
            yield return new ElementoDoTexto(atual.Objeto, profundidade);
            EmpilharFilhos(pilha, atual.Objeto, profundidade);
        }
    }

    private static void EmpilharFilhos(Stack<ElementoDoTexto> pilha, MarkdownObject objeto, int profundidade)
    {
        if (objeto is ContainerBlock bloco)
        {
            EmpilharBlocos(pilha, bloco, profundidade);
        }
        else if (objeto is LeafBlock { Inline: not null } folha)
        {
            pilha.Push(new ElementoDoTexto(folha.Inline, profundidade));
        }
        else if (objeto is ContainerInline trecho)
        {
            EmpilharTrechos(pilha, trecho, profundidade);
        }
    }

    private static void EmpilharBlocos(Stack<ElementoDoTexto> pilha, ContainerBlock bloco, int profundidade)
    {
        for (int i = bloco.Count - 1; i >= 0; i--)
        {
            pilha.Push(new ElementoDoTexto(bloco[i], profundidade));
        }
    }

    private static void EmpilharTrechos(Stack<ElementoDoTexto> pilha, ContainerInline trecho, int profundidade)
    {
        for (Inline? filho = trecho.LastChild; filho is not null; filho = filho.PreviousSibling)
        {
            pilha.Push(new ElementoDoTexto(filho, profundidade));
        }
    }
}
