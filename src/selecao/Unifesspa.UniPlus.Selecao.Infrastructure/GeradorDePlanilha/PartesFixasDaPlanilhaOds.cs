namespace Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePlanilha;

using System.Xml;

using Unifesspa.UniPlus.ArquivosEnviados;

using static XmlDoOds;

/// <summary>
/// As partes que não dependem da aba: o índice do pacote, o idioma do texto, a página e os dados sobre o arquivo, sem autoria.
/// </summary>
internal static class PartesFixasDaPlanilhaOds
{
    /// <summary>A página em que a aba é impressa: A4 deitada.</summary>
    internal const string Pagina = "Default";

    private const string Folha = "a4-deitada";

    internal static void Manifesto(XmlWriter xml)
    {
        xml.AbrirParte(Manifest, "manifest");
        EscreverEntrada(xml, "/", TiposDeMidiaDeArquivo.Ods);
        EscreverEntrada(xml, "content.xml", "text/xml");
        EscreverEntrada(xml, "styles.xml", "text/xml");
        EscreverEntrada(xml, "meta.xml", "text/xml");
        xml.WriteEndDocument();
    }

    internal static void Estilos(XmlWriter xml)
    {
        xml.AbrirParte(Office, "document-styles", Style, Fo);
        EscreverIdioma(xml);
        EscreverFolha(xml);
        EscreverPagina(xml);
        xml.WriteEndDocument();
    }

    private static void EscreverIdioma(XmlWriter xml)
    {
        xml.Abrir(Office, "styles");
        xml.Abrir(Style, "default-style");
        xml.Atributo(Style, "family", "table-cell");
        xml.Abrir(Style, "text-properties");
        xml.Atributo(Fo, "language", "pt");
        xml.Atributo(Fo, "country", "BR");
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void EscreverFolha(XmlWriter xml)
    {
        xml.Abrir(Office, "automatic-styles");
        xml.Abrir(Style, "page-layout");
        xml.Atributo(Style, "name", Folha);
        xml.Abrir(Style, "page-layout-properties");
        xml.Atributo(Fo, "page-width", "297mm");
        xml.Atributo(Fo, "page-height", "210mm");
        xml.Atributo(Style, "print-orientation", "landscape");
        xml.Atributo(Fo, "margin", "10mm");
        xml.WriteEndElement();
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    private static void EscreverPagina(XmlWriter xml)
    {
        xml.Abrir(Office, "master-styles");
        xml.Abrir(Style, "master-page");
        xml.Atributo(Style, "name", Pagina);
        xml.Atributo(Style, "page-layout-name", Folha);
        xml.WriteEndElement();
        xml.WriteEndElement();
    }

    internal static void Metadados(XmlWriter xml, string titulo)
    {
        xml.AbrirParte(Office, "document-meta", Dc);
        xml.Abrir(Office, "meta");
        xml.WriteElementString(Dc.Prefixo, "title", Dc.Endereco, TextoAceito(titulo));
        xml.WriteElementString(Dc.Prefixo, "language", Dc.Endereco, Idioma);
        xml.WriteEndDocument();
    }

    private static void EscreverEntrada(XmlWriter xml, string caminho, string tipoDeMidia)
    {
        xml.Abrir(Manifest, "file-entry");
        xml.Atributo(Manifest, "full-path", caminho);
        xml.Atributo(Manifest, "media-type", tipoDeMidia);
        xml.WriteEndElement();
    }
}
