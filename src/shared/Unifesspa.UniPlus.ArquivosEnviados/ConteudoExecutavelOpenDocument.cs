namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.IO.Compression;
using System.Xml;

internal static class ConteudoExecutavelOpenDocument
{
    private const int LimiteDoXml = 10 * 1024 * 1024;
    private const string Office = "urn:oasis:names:tc:opendocument:xmlns:office:1.0";
    private const string Script = "urn:oasis:names:tc:opendocument:xmlns:script:1.0";
    private const string Manifesto = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";

    public static bool Contem(ZipArchive pacote)
    {
        HashSet<string> partesEncontradas = new(StringComparer.OrdinalIgnoreCase);
        int bytesLidos = 0;
        foreach (ZipArchiveEntry entrada in pacote.Entries)
        {
            if (!EhParteConferida(entrada.FullName)) { continue; }
            if (!partesEncontradas.Add(entrada.FullName) || ContemNoXml(entrada, ref bytesLidos)) { return true; }
        }

        return false;
    }

    private static bool EhParteConferida(string nome) =>
        string.Equals(nome, "content.xml", StringComparison.OrdinalIgnoreCase)
        || string.Equals(nome, "styles.xml", StringComparison.OrdinalIgnoreCase)
        || string.Equals(nome, "META-INF/manifest.xml", StringComparison.OrdinalIgnoreCase);

    private static bool ContemNoXml(ZipArchiveEntry entrada, ref int bytesLidos)
    {
        if (entrada.Length > LimiteDoXml - bytesLidos) { return true; }
        using Stream stream = entrada.Open();
        using MemoryStream xml = new();
        if (!LerDentroDoLimite(stream, xml, ref bytesLidos)) { return true; }
        xml.Position = 0;
        return ContemElementoExecutavel(xml);
    }

    private static bool ContemElementoExecutavel(Stream xml)
    {
        using XmlReader leitor = XmlReader.Create(xml, new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = LimiteDoXml,
        });
        while (leitor.Read())
        {
            if (leitor.NodeType != XmlNodeType.Element) { continue; }
            if (EhElementoExecutavel(leitor)) { return true; }
        }

        return false;
    }

    private static bool LerDentroDoLimite(Stream stream, MemoryStream xml, ref int bytesLidos)
    {
        byte[] buffer = new byte[8192];
        int quantidade;
        while ((quantidade = stream.Read(buffer, 0, Math.Min(buffer.Length, LimiteDoXml - bytesLidos + 1))) > 0)
        {
            bytesLidos += quantidade;
            if (bytesLidos > LimiteDoXml) { return false; }
            xml.Write(buffer, 0, quantidade);
        }

        return true;
    }
    private static bool EhElementoExecutavel(XmlReader leitor) =>
        (leitor.NamespaceURI == Script && leitor.LocalName == "event-listener")
        || (leitor.NamespaceURI == Office && leitor.LocalName == "script")
        || string.Equals(leitor.GetAttribute("media-type", Manifesto), "application/vnd.sun.star.oleobject", StringComparison.OrdinalIgnoreCase);
}
