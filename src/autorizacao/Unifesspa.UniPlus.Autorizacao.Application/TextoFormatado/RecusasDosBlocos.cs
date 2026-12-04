namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

using Markdig.Extensions.Alerts;
using Markdig.Syntax;

using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

internal static class RecusasDosBlocos
{
    public static void Adicionar(ElementoDoTexto elemento, string texto, List<RecusaDoTextoFormatado> recusas)
    {
        MarkdownObject objeto = elemento.Objeto;
        MotivoDaRecusaDoTextoFormatado? motivo = Identificar(elemento, texto);
        if (motivo is not null)
        {
            recusas.Add(new RecusaDoTextoFormatado(objeto.Line + 1, motivo.Value));
        }

        if (objeto is AlertBlock { Parent: not MarkdownDocument }
            || objeto is QuoteBlock { Parent: not MarkdownDocument } citacao && MarcadorValido(citacao, texto))
        {
            recusas.Add(new RecusaDoTextoFormatado(objeto.Line + 1, MotivoDaRecusaDoTextoFormatado.DestaqueForaDoNivelDeCima));
        }
    }

    private static MotivoDaRecusaDoTextoFormatado? Identificar(ElementoDoTexto elemento, string texto) => elemento.Objeto switch
    {
        HtmlBlock => MotivoDaRecusaDoTextoFormatado.HtmlNoTexto,
        CodeBlock => MotivoDaRecusaDoTextoFormatado.TrechoDeCodigo,
        HeadingBlock { Level: > 4 } => MotivoDaRecusaDoTextoFormatado.TituloAcimaDoNivelQuatro,
        AlertBlock alerta when !MarcadorDeDestaque.Aceito(alerta.Kind.ToString()) => MotivoDaRecusaDoTextoFormatado.DestaqueDesconhecido,
        AlertBlock => null,
        QuoteBlock citacao => IdentificarCitacao(citacao, texto),
        ThematicBreakBlock => MotivoDaRecusaDoTextoFormatado.LinhaDeSeparacao,
        ListBlock when elemento.ProfundidadeDaLista == 5 => MotivoDaRecusaDoTextoFormatado.ListaAcimaDoNivelQuatro,
        _ => null,
    };

    private static MotivoDaRecusaDoTextoFormatado? IdentificarCitacao(QuoteBlock citacao, string texto)
    {
        if (MarcadorValido(citacao, texto))
        {
            return null;
        }

        return ComecaComMarcador(citacao, texto) ? MotivoDaRecusaDoTextoFormatado.DestaqueDesconhecido
            : MotivoDaRecusaDoTextoFormatado.CitacaoComum;
    }

    private static bool MarcadorValido(QuoteBlock bloco, string texto)
    {
        string[] linhas = texto.Split('\n');
        if (bloco.Line < 0 || bloco.Line >= linhas.Length)
        {
            return false;
        }

        string linha = linhas[bloco.Line].TrimStart(' ', '>').Trim();
        return linha.StartsWith("[!", StringComparison.Ordinal) && linha.EndsWith(']')
            && MarcadorDeDestaque.Aceito(linha[2..^1]);
    }

    private static bool ComecaComMarcador(QuoteBlock bloco, string texto)
    {
        string[] linhas = texto.Split('\n');
        return bloco.Line >= 0 && bloco.Line < linhas.Length
            && linhas[bloco.Line].TrimStart(' ', '>').StartsWith("[!", StringComparison.Ordinal);
    }
}
