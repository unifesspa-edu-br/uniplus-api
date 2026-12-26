namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;

using System.Xml;

/// <summary>Os espaços de nomes do formato ODF e o que as partes em XML da planilha escrevem do mesmo modo.</summary>
internal static class XmlDoOds
{
    internal const string Versao = "1.3";
    internal const string Idioma = "pt-BR";

    internal static readonly EspacoDeNomes Office = new("office", "urn:oasis:names:tc:opendocument:xmlns:office:1.0");
    internal static readonly EspacoDeNomes Table = new("table", "urn:oasis:names:tc:opendocument:xmlns:table:1.0");
    internal static readonly EspacoDeNomes Text = new("text", "urn:oasis:names:tc:opendocument:xmlns:text:1.0");
    internal static readonly EspacoDeNomes Style = new("style", "urn:oasis:names:tc:opendocument:xmlns:style:1.0");
    internal static readonly EspacoDeNomes Fo = new("fo", "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0");
    internal static readonly EspacoDeNomes Manifest = new("manifest", "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0");
    internal static readonly EspacoDeNomes Dc = new("dc", "http://purl.org/dc/elements/1.1/");

    /// <summary>Começa a parte, com a versão do formato e os espaços de nomes que ela usa.</summary>
    /// <remarks>Declarados no primeiro elemento, os espaços de nomes não se repetem em cada célula.</remarks>
    internal static void AbrirParte(this XmlWriter xml, EspacoDeNomes daParte, string nome, params EspacoDeNomes[] usados)
    {
        xml.WriteStartDocument();
        xml.Abrir(daParte, nome);
        foreach (EspacoDeNomes espaco in usados)
        {
            xml.WriteAttributeString("xmlns", espaco.Prefixo, ns: null, espaco.Endereco);
        }

        xml.Atributo(daParte, "version", Versao);
    }

    internal static void Abrir(this XmlWriter xml, EspacoDeNomes espaco, string nome) =>
        xml.WriteStartElement(espaco.Prefixo, nome, espaco.Endereco);

    internal static void Atributo(this XmlWriter xml, EspacoDeNomes espaco, string nome, string valor) =>
        xml.WriteAttributeString(espaco.Prefixo, nome, espaco.Endereco, valor);

    // Além do que também não vai ao PDF, o XML recusa U+FFFE e U+FFFF: um só deles impediria o arquivo inteiro.
    internal static string TextoAceito(string texto) => TextoDoArquivoGerado.SoOsCaracteresQueAparecem(texto)
        .Replace("\uFFFE", string.Empty, StringComparison.Ordinal)
        .Replace("\uFFFF", string.Empty, StringComparison.Ordinal);

    internal sealed record EspacoDeNomes(string Prefixo, string Endereco);
}
