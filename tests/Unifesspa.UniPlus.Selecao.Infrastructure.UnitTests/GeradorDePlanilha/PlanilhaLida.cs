namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePlanilha;

using System.IO.Compression;
using System.Xml.Linq;

/// <summary>Lê de volta o que um arquivo ODS gerado traz.</summary>
internal static class PlanilhaLida
{
    internal static readonly XNamespace Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    internal static readonly XNamespace Table = "urn:oasis:names:tc:opendocument:xmlns:table:1.0";
    internal static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";
    internal static readonly XNamespace Style = "urn:oasis:names:tc:opendocument:xmlns:style:1.0";
    internal static readonly XNamespace Fo = "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0";
    internal static readonly XNamespace Manifest = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";
    internal static readonly XNamespace Dc = "http://purl.org/dc/elements/1.1/";

    internal static ZipArchive Abrir(byte[] ods) => new(new MemoryStream(ods), ZipArchiveMode.Read);

    internal static byte[] Bytes(ZipArchiveEntry entrada)
    {
        using Stream origem = entrada.Open();
        using MemoryStream copia = new();
        origem.CopyTo(copia);
        return copia.ToArray();
    }

    internal static XDocument Parte(byte[] ods, string nome)
    {
        using ZipArchive pacote = Abrir(ods);
        using Stream origem = pacote.GetEntry(nome)!.Open();
        return XDocument.Load(origem, LoadOptions.PreserveWhitespace);
    }

    internal static XElement Aba(byte[] ods) => Parte(ods, "content.xml").Descendants(Table + "table").Single();

    internal static string[] Celulas(XElement linha) => [.. linha.Elements(Table + "table-cell").Select(Texto)];

    /// <summary>O estilo da aba com o nome dado, declarado junto do conteúdo.</summary>
    internal static XElement Estilo(byte[] ods, XAttribute? nome) =>
        Parte(ods, "content.xml").Descendants(Style + "style").Single(estilo => estilo.Attribute(Style + "name")!.Value == nome!.Value);

    internal static string Propriedade(byte[] ods, XAttribute? estilo, string grupo, XName propriedade) =>
        Estilo(ods, estilo).Element(Style + grupo)!.Attribute(propriedade)!.Value;

    // O elemento de espaço vale tantos espaços quantos o atributo diz.
    internal static string Texto(XElement celula) => string.Concat(celula.Element(Text + "p")!.Nodes().Select(static no =>
        no is XElement espacos ? new string(' ', (int)espacos.Attribute(Text + "c")!) : ((XText)no).Value));
}
