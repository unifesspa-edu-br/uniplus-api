namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Unicode;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>
/// Monta a página HTML que vira o PDF. É o único lugar em que o texto do documento entra na página, e todo ele passa por
/// <see cref="Escapar"/> ou por <see cref="EscaparNaCelula"/>, porque nome e motivo são escritos por pessoas.
/// </summary>
internal static class PaginaHtmlDoDocumento
{
    internal const string Idioma = "pt-BR";

    internal const string InstrucaoDoCarimbo = "Coloque o carimbo da assinatura no espaço ao lado do seu nome.";

    // O parágrafo ocupa a largura entre as margens da página, que o navegador não aplica ao rodapé.
    private const string InicioDoRodape = $$"""
        <!DOCTYPE html>
        <html lang="{{Idioma}}">
        <head>
        <meta charset="utf-8">
        <style>
        .rodape { box-sizing: border-box; width: 100%; margin: 0; padding: 0 1.5cm; font-family: sans-serif; font-size: 9pt; line-height: 12pt; color: #000; text-align: center; overflow-wrap: break-word; }
        </style>
        </head>
        <body>

        """;

    // O navegador preenche os elementos com as classes pageNumber e totalPages.
    private const string FimDoRodape = """
        <p class="rodape">Página <span class="pageNumber"></span> de <span class="totalPages"></span></p>
        </body>
        </html>
        """;

    // A política de conteúdo proíbe qualquer busca: mesmo que um texto escapasse como marcação, nada seria carregado.
    // O espaço para o carimbo da assinatura, de 200 por 60 pontos, é só o recuo do parágrafo do nome: não há elemento vazio nem borda que o
    // leitor de tela anuncie, e ele nunca se separa do nome na quebra de página. Os 20 pontos a mais afastam o carimbo do nome.
    // A tabela foi conferida com até oito colunas, em página deitada: com a nona, confira no PDF se nada passa da borda direita.
    private const string InicioDoCabecalho = $$"""
        <!DOCTYPE html>
        <html lang="{{Idioma}}">
        <head>
        <meta charset="utf-8">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
        <style>
        body { margin: 0; font-family: sans-serif; font-size: 10pt; color: #000; background: #fff; }
        h1 { font-size: 16pt; }
        h2 { font-size: 13pt; break-inside: avoid; break-after: avoid; }
        table { width: 100%; margin-bottom: 12pt; border-collapse: collapse; }
        caption { padding-bottom: 4pt; font-weight: bold; text-align: left; break-inside: avoid; break-after: avoid; }
        thead { display: table-header-group; }
        tr { break-inside: avoid; }
        th, td { padding: 3pt 4pt; border: 1px solid #595959; text-align: left; vertical-align: top; overflow-wrap: break-word; }
        th { background: #e6e6e6; }
        .assinantes p { margin: 0 0 8pt; break-after: avoid; }
        .assinantes .assinante { width: 280pt; min-height: 60pt; margin: 0 0 12pt; padding-right: 220pt; break-inside: avoid; break-after: auto; overflow-wrap: break-word; }
        </style>

        """;

    // Só a palavra mais longa que isto ganha pontos em que pode mudar de linha: as comuns nunca saem cortadas.
    private const int LetrasEntrePontosDeQuebra = 20;

    // O elemento só permite a quebra: não acrescenta espaço nem hífen ao texto que se copia do PDF ou que o leitor de tela lê.
    private const string PontoDeQuebra = "<wbr>";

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

        AcrescentarAssinantes(pagina, documento.Assinantes);
        return pagina.Append("</body>\n</html>\n").ToString();
    }

    /// <summary>O rodapé de cada página: o local e a data, quem assina e o número da página.</summary>
    internal static string Rodape(AssinantesDoDocumento assinantes)
    {
        ArgumentNullException.ThrowIfNull(assinantes);

        StringBuilder rodape = new(InicioDoRodape);
        AcrescentarParagrafo(rodape, "rodape", assinantes.LocalEData);
        AcrescentarParagrafo(rodape, "rodape", NomesEmUmaLinha(assinantes));
        return rodape.Append(FimDoRodape).ToString();
    }

    internal static string NomesEmUmaLinha(AssinantesDoDocumento assinantes) => $"Assinantes: {string.Join(", ", assinantes.Nomes)}";

    private static void AcrescentarAssinantes(StringBuilder pagina, AssinantesDoDocumento assinantes)
    {
        pagina.Append("<section class=\"assinantes\">\n");
        AcrescentarElemento(pagina, "h2", "Assinantes");
        AcrescentarElemento(pagina, "p", assinantes.LocalEData);
        AcrescentarElemento(pagina, "p", InstrucaoDoCarimbo);

        foreach (string nome in assinantes.Nomes)
        {
            AcrescentarParagrafo(pagina, "assinante", nome);
        }

        pagina.Append("</section>\n");
    }

    private static void AcrescentarParagrafo(StringBuilder pagina, string classe, string texto) =>
        pagina.Append("<p class=\"").Append(classe).Append("\">").Append(Escapar(texto)).Append("</p>\n");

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
                .Append(EscaparNaCelula(celula))
                .Append("</").Append(elemento).Append('>');
        }

        pagina.Append("</tr>\n");
    }

    private static void AcrescentarElemento(StringBuilder pagina, string elemento, string texto) =>
        pagina.Append('<').Append(elemento).Append('>')
            .Append(Escapar(texto))
            .Append("</").Append(elemento).Append(">\n");

    private static string Escapar(string texto) => Codificador.Encode(SoOsCaracteresQueAparecem(texto));

    // Sem os pontos de quebra, a palavra longa alargaria a coluna, e a tabela passaria da borda da página.
    private static string EscaparNaCelula(string texto) =>
        string.Join(' ', SoOsCaracteresQueAparecem(texto).Split(' ').Select(EscaparPalavra));

    // Cada parte é escapada depois do corte, que fica entre letras inteiras: nunca dentro de um caractere especial já trocado, de um par
    // substituto ou de uma letra com o acento combinado.
    private static string EscaparPalavra(string palavra) => palavra.Length <= LetrasEntrePontosDeQuebra
        ? Codificador.Encode(palavra)
        : string.Join(PontoDeQuebra, Letras(palavra).Chunk(LetrasEntrePontosDeQuebra).Select(static parte => Codificador.Encode(string.Concat(parte))));

    private static IEnumerable<string> Letras(string palavra)
    {
        TextElementEnumerator letras = StringInfo.GetTextElementEnumerator(palavra);
        while (letras.MoveNext())
        {
            yield return letras.GetTextElement();
        }
    }

    private static string SoOsCaracteresQueAparecem(string texto)
    {
        StringBuilder visivel = new(texto.Length);

        foreach (Rune caractere in texto.EnumerateRunes().Where(PodeAparecer))
        {
            visivel.Append(Rune.IsWhiteSpace(caractere) ? " " : caractere.ToString());
        }

        return visivel.ToString();
    }

    // Quebra de linha e tabulação também são caracteres de controle, mas viram espaço para não juntar palavras.
    private static bool PodeAparecer(Rune caractere) =>
        Rune.IsWhiteSpace(caractere) || (!Rune.IsControl(caractere) && !MudaADirecaoDoTexto(caractere));

    // Marcas, sobreposições e isolamentos de direção do Unicode. Os caracteres que juntam ou separam letras
    // (U+200C e U+200D) ficam de fora porque fazem parte da escrita de nomes legítimos.
    private static bool MudaADirecaoDoTexto(Rune caractere) =>
        caractere.Value is 0x061C or 0x200E or 0x200F or (>= 0x202A and <= 0x202E) or (>= 0x2066 and <= 0x2069);
}
