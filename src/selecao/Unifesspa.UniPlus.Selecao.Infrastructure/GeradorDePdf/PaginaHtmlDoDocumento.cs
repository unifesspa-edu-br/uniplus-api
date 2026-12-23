namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Monta a página HTML que vira o PDF. É o único lugar em que o texto do documento entra na página, e todo ele passa por
/// <see cref="Escapar"/>, porque nome e motivo são escritos por pessoas.
/// </summary>
internal static class PaginaHtmlDoDocumento
{
    internal const string Idioma = "pt-BR";

    /// <summary>O rodapé de cada página. O navegador preenche os elementos com as classes <c>pageNumber</c> e <c>totalPages</c>.</summary>
    internal const string Rodape = $$"""
        <!DOCTYPE html>
        <html lang="{{Idioma}}">
        <head>
        <meta charset="utf-8">
        <style>.rodape { width: 100%; margin: 0; font-family: sans-serif; font-size: 9pt; color: #000; text-align: center; }</style>
        </head>
        <body><p class="rodape">Página <span class="pageNumber"></span> de <span class="totalPages"></span></p></body>
        </html>
        """;

    // A política de conteúdo proíbe qualquer busca: mesmo que um texto escapasse como marcação, nada seria carregado.
    private const string InicioDoCabecalho = $$"""
        <!DOCTYPE html>
        <html lang="{{Idioma}}">
        <head>
        <meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
        <style>
        body { margin: 0; font-family: sans-serif; font-size: 10pt; color: #000; background: #fff; }
        h1 { font-size: 16pt; }
        h2 { font-size: 13pt; break-after: avoid; }
        table { width: 100%; margin-bottom: 12pt; border-collapse: collapse; }
        caption { padding-bottom: 4pt; font-weight: bold; text-align: left; break-after: avoid; }
        thead { display: table-header-group; }
        tr { break-inside: avoid; }
        th, td { padding: 3pt 4pt; border: 1px solid #595959; text-align: left; vertical-align: top; overflow-wrap: anywhere; }
        th { background: #e6e6e6; }
        </style>

        """;

    private static readonly HtmlEncoder Codificador = HtmlEncoder.Create(UnicodeRanges.All);

    internal static string Montar(DocumentoComTabelas documento)
    {
        ArgumentNullException.ThrowIfNull(documento);

        StringBuilder pagina = new(InicioDoCabecalho);
        AcrescentarElemento(pagina, "title", documento.Titulo);
        pagina.Append("</head>\n<body>\n");
        AcrescentarElemento(pagina, "h1", documento.Titulo);

        foreach (SecaoDoDocumento secao in documento.Secoes)
        {
            AcrescentarSecao(pagina, secao);
        }

        return pagina.Append("</body>\n</html>\n").ToString();
    }

    private static void AcrescentarSecao(StringBuilder pagina, SecaoDoDocumento secao)
    {
        pagina.Append("<section>\n");
        AcrescentarElemento(pagina, "h2", secao.Titulo);

        foreach (TabelaDoDocumento tabela in secao.Tabelas)
        {
            AcrescentarTabela(pagina, tabela);
        }

        pagina.Append("</section>\n");
    }

    private static void AcrescentarTabela(StringBuilder pagina, TabelaDoDocumento tabela)
    {
        pagina.Append("<table>\n");
        AcrescentarElemento(pagina, "caption", tabela.Legenda);

        pagina.Append("<thead>\n");
        AcrescentarLinha(pagina, "th", " scope=\"col\"", tabela.Cabecalhos);
        pagina.Append("</thead>\n<tbody>\n");

        foreach (IReadOnlyList<string> linha in tabela.Linhas)
        {
            AcrescentarLinha(pagina, "td", string.Empty, linha);
        }

        pagina.Append("</tbody>\n</table>\n");
    }

    private static void AcrescentarLinha(
        StringBuilder pagina, string elemento, string atributos, IReadOnlyList<string> celulas)
    {
        pagina.Append("<tr>");

        foreach (string celula in celulas)
        {
            pagina.Append('<').Append(elemento).Append(atributos).Append('>')
                .Append(Escapar(celula))
                .Append("</").Append(elemento).Append('>');
        }

        pagina.Append("</tr>\n");
    }

    private static void AcrescentarElemento(StringBuilder pagina, string elemento, string texto) =>
        pagina.Append('<').Append(elemento).Append('>')
            .Append(Escapar(texto))
            .Append("</").Append(elemento).Append(">\n");

    private static string Escapar(string texto)
    {
        StringBuilder visivel = new(texto.Length);

        foreach (Rune caractere in texto.EnumerateRunes().Where(PodeAparecer))
        {
            visivel.Append(Rune.IsWhiteSpace(caractere) ? " " : caractere.ToString());
        }

        return Codificador.Encode(visivel.ToString());
    }

    // Quebra de linha e tabulação também são caracteres de controle, mas viram espaço para não juntar palavras.
    private static bool PodeAparecer(Rune caractere) =>
        Rune.IsWhiteSpace(caractere) || (!Rune.IsControl(caractere) && !MudaADirecaoDoTexto(caractere));

    // Marcas, sobreposições e isolamentos de direção do Unicode. Os caracteres que juntam ou separam letras
    // (U+200C e U+200D) ficam de fora porque fazem parte da escrita de nomes legítimos.
    private static bool MudaADirecaoDoTexto(Rune caractere) =>
        caractere.Value is 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
