namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Monta um ODT ou ODS em memória, com o manifesto que declara cada parte.</summary>
internal sealed class DocumentoOpenDocumentBuilder
{
    private const string EspacoDoManifesto = "urn:oasis:names:tc:opendocument:xmlns:manifest:1.0";

    private const string Espacos =
        "xmlns:office=\"urn:oasis:names:tc:opendocument:xmlns:office:1.0\" xmlns:text=\"urn:oasis:names:tc:opendocument:xmlns:text:1.0\""
        + " xmlns:table=\"urn:oasis:names:tc:opendocument:xmlns:table:1.0\" xmlns:meta=\"urn:oasis:names:tc:opendocument:xmlns:meta:1.0\""
        + " xmlns:draw=\"urn:oasis:names:tc:opendocument:xmlns:drawing:1.0\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\""
        + " xmlns:xlink=\"http://www.w3.org/1999/xlink\" xmlns:loext=\"urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0\"";

    private readonly string _tipo;
    private readonly List<(string Nome, string Conteudo)> _partes = [];
    private string _extraNoManifesto = string.Empty;

    private DocumentoOpenDocumentBuilder(string tipo, string corpo)
    {
        _tipo = tipo;
        Com("content.xml", Conteudo(corpo));
    }

    public static DocumentoOpenDocumentBuilder Odt(string corpo = "<text:p>Modelo de declaração</text:p>") =>
        new(ArquivosDeModeloDeTeste.ContentTypeOdt, $"<office:text>{corpo}</office:text>");

    public static DocumentoOpenDocumentBuilder Ods(string corpo = "<table:table table:name=\"Plan1\"/>") =>
        new("application/vnd.oasis.opendocument.spreadsheet", $"<office:spreadsheet>{corpo}</office:spreadsheet>");

    public static string Conteudo(string corpo) =>
        $"""<?xml version="1.0" encoding="UTF-8"?><office:document-content {Espacos}><office:body>{corpo}</office:body></office:document-content>""";

    public static string Metadados(string metadados) =>
        $"""<?xml version="1.0" encoding="UTF-8"?><office:document-meta {Espacos}><office:meta>{metadados}</office:meta></office:document-meta>""";

    public DocumentoOpenDocumentBuilder Com(string nome, string conteudo)
    {
        _partes.Add((nome, conteudo));
        return this;
    }

    public DocumentoOpenDocumentBuilder ComNoManifesto(string linhas)
    {
        _extraNoManifesto = linhas;
        return this;
    }

    public byte[] Montar() =>
        ArquivosDeModeloDeTeste.ComPartes([("mimetype", _tipo), .. _partes, ("META-INF/manifest.xml", Manifesto())]);

    private string Manifesto() =>
        $"""<manifest:manifest xmlns:manifest="{EspacoDoManifesto}"><manifest:file-entry manifest:full-path="/" manifest:media-type="{_tipo}"/>"""
        + string.Concat(_partes.Select(static parte => $"""<manifest:file-entry manifest:full-path="{parte.Nome}" manifest:media-type="text/xml"/>"""))
        + _extraNoManifesto
        + "</manifest:manifest>";
}
