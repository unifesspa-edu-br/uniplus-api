namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Security;

using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Monta um DOCX ou XLSX em memória com as relações e os tipos declarados que o formato exige. As partes usam os prefixos
/// de nome do próprio Office: <c>w</c> no Word e nenhum no Excel.
/// </summary>
internal sealed class DocumentoDoOfficeBuilder
{
    public const string EspacoDoWord = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    public const string EspacoDoExcel = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    public const string Relacoes = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    public const string RelacoesDoPacote = "http://schemas.openxmlformats.org/package/2006/relationships";

    private const string Word = "application/vnd.openxmlformats-officedocument.wordprocessingml.";
    private const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

    private readonly string _principal;
    private readonly List<(string Nome, string Conteudo)> _partes = [];
    private readonly Dictionary<string, string> _tipos = new(StringComparer.Ordinal);
    private readonly SortedDictionary<string, string> _relacoes = new(StringComparer.Ordinal);
    private int _ultimaRelacao;

    private DocumentoDoOfficeBuilder(string principal, string conteudo, string tipo)
    {
        _principal = principal;
        Com(principal, conteudo, tipo, $"{Relacoes}/officeDocument", origem: string.Empty);
    }

    public static DocumentoDoOfficeBuilder Docx(string corpo = "<w:p><w:r><w:t>Modelo de declaração</w:t></w:r></w:p>") =>
        new("word/document.xml", DoWord("document", $"<w:body>{corpo}</w:body>"), Word + "document.main+xml");

    public static DocumentoDoOfficeBuilder Xlsx(string conteudo = "<sheets/>") =>
        new("xl/workbook.xml", DoExcel("workbook", conteudo), Excel + "sheet.main+xml");

    public static string DoWord(string raiz, string conteudo) =>
        $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><w:{raiz} xmlns:w="{EspacoDoWord}">{conteudo}</w:{raiz}>""";

    public static string DoExcel(string raiz, string conteudo) =>
        $"""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><{raiz} xmlns="{EspacoDoExcel}">{conteudo}</{raiz}>""";

    /// <summary>Acrescenta uma parte, com o tipo declarado e a relação que a liga à origem.</summary>
    /// <param name="origem">A parte que usa a nova; a principal quando não informada, e o pacote quando vazia.</param>
    public DocumentoDoOfficeBuilder Com(string nome, string conteudo, string? tipo = null, string? relacao = null, string? origem = null)
    {
        _partes.Add((nome, conteudo));
        if (tipo is not null)
        {
            _tipos.Add(nome, tipo);
        }

        return relacao is null ? this : ComRelacao(relacao, "/" + nome, origem: origem);
    }

    public DocumentoDoOfficeBuilder ComParteDoWord(string nome, string raiz, string conteudo) =>
        Com($"word/{nome}.xml", DoWord(raiz, conteudo), $"{Word}{nome}+xml", $"{Relacoes}/{nome}");

    public DocumentoDoOfficeBuilder ComParteDoExcel(string nome, string raiz, string conteudo) =>
        Com($"xl/{nome}.xml", DoExcel(raiz, conteudo), $"{Excel}{nome}+xml", $"{Relacoes}/{nome}");

    public DocumentoDoOfficeBuilder ComRelacao(string tipo, string destino, string modo = "Internal", string? origem = null)
    {
        string arquivo = ArquivoDasRelacoes(origem ?? _principal);
        _relacoes[arquivo] = _relacoes.GetValueOrDefault(arquivo)
            + $"""<Relationship Id="rId{++_ultimaRelacao}" Type="{tipo}" Target="{SecurityElement.Escape(destino)}" TargetMode="{modo}"/>""";

        return this;
    }

    public byte[] Montar() =>
        ArquivosDeModeloDeTeste.ComPartes(
        [
            ("[Content_Types].xml", Tipos()),
            .. _relacoes.Select(static relacoes => (relacoes.Key, $"""<Relationships xmlns="{RelacoesDoPacote}">{relacoes.Value}</Relationships>""")),
            .. _partes,
        ]);

    private static string ArquivoDasRelacoes(string origem)
    {
        int nome = origem.LastIndexOf('/') + 1;
        return $"{origem[..nome]}_rels/{origem[nome..]}.rels";
    }

    private string Tipos() =>
        """<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="xml" ContentType="application/xml"/>"""
        + """<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>"""
        + string.Concat(_tipos.Select(static tipo => $"""<Override PartName="/{tipo.Key}" ContentType="{tipo.Value}"/>"""))
        + "</Types>";
}
