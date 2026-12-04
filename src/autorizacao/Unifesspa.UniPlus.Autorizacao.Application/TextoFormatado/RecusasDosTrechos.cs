namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

using Markdig.Syntax;
using Markdig.Syntax.Inlines;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

internal static class RecusasDosTrechos
{
    public static void Adicionar(ElementoDoTexto elemento, List<RecusaDoTextoFormatado> recusas)
    {
        MarkdownObject objeto = elemento.Objeto;
        MotivoDaRecusaDoTextoFormatado? motivo = Identificar(objeto);
        if (motivo is not null)
        {
            recusas.Add(new RecusaDoTextoFormatado(objeto.Line + 1, motivo.Value));
        }
    }

    private static MotivoDaRecusaDoTextoFormatado? Identificar(MarkdownObject objeto) => objeto switch
    {
        HtmlInline => MotivoDaRecusaDoTextoFormatado.HtmlNoTexto,
        LinkInline { IsImage: true } => MotivoDaRecusaDoTextoFormatado.Imagem,
        CodeInline => MotivoDaRecusaDoTextoFormatado.TrechoDeCodigo,
        EmphasisInline { DelimiterChar: '~' } => MotivoDaRecusaDoTextoFormatado.TextoRiscado,
        LinkInline link when !DestinoDeLinkAceito.Conferir(link.Url) => MotivoDaRecusaDoTextoFormatado.LinkComDestinoNaoAceito,
        AutolinkInline link when !DestinoDeLinkAceito.Conferir(link.IsEmail ? "mailto:" + link.Url : link.Url) => MotivoDaRecusaDoTextoFormatado.LinkComDestinoNaoAceito,
        _ => null,
    };
}
