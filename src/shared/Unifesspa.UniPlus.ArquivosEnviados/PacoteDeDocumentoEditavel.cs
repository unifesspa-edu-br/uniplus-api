namespace Unifesspa.UniPlus.ArquivosEnviados;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Xml;

internal static class PacoteDeDocumentoEditavel
{
    /// <summary>Teto de entradas no pacote: um documento de texto não chega perto disso.</summary>
    private const int MaximoDeEntradas = 5_000;

    /// <summary>Teto de cada XML lido do DOCX (<c>[Content_Types].xml</c> e <c>_rels/.rels</c>).</summary>
    private const int TamanhoMaximoDoXmlLido = 1024 * 1024;

    private const string ContentTypeDoDocumentoPrincipalDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml";

    private static readonly byte[] CabecalhoZip = [0x50, 0x4B, 0x03, 0x04];

    public static VeredictoDoConteudo Validar(FormatoDeArquivo formato, byte[] conteudo)
    {
        if (conteudo.Length < CabecalhoZip.Length || !conteudo.AsSpan(0, CabecalhoZip.Length).SequenceEqual(CabecalhoZip))
        {
            return VeredictoDoConteudo.Diverge;
        }

        try
        {
            using ZipArchive pacote = new(new MemoryStream(conteudo, writable: false), ZipArchiveMode.Read);
            return pacote.Entries.Count > MaximoDeEntradas ? VeredictoDoConteudo.Diverge : ValidarPacote(pacote, formato, conteudo);
        }
        catch (Exception erro) when (erro is InvalidDataException or XmlException)
        {
            return VeredictoDoConteudo.Diverge;
        }
    }

    private static VeredictoDoConteudo ValidarPacote(ZipArchive pacote, FormatoDeArquivo formato, byte[] conteudo) =>
        formato is FormatoDeArquivo.Docx or FormatoDeArquivo.Xlsx
            ? ValidarOffice(pacote, formato)
            : ValidarOpenDocument(pacote, conteudo, formato);

    /// <summary>
    /// O documento principal do pacote é a parte que <c>_rels/.rels</c> aponta como
    /// <c>officeDocument</c> — o nome dela varia (<c>/word/document.xml</c>,
    /// <c>/word/document2.xml</c>) e não diferencia caixa —, e é de texto quando o
    /// <c>[Content_Types].xml</c> a declara com o tipo do documento principal do Word.
    /// </summary>
    private static VeredictoDoConteudo ValidarOffice(ZipArchive pacote, FormatoDeArquivo formato)
    {
        if (pacote.Entries.Any(static entrada => ConteudoExecutavelDoPacoteOffice.Contem(entrada.FullName)))
        {
            return VeredictoDoConteudo.ContemConteudoExecutavel;
        }

        string? principal = ParteDoDocumentoPrincipal(pacote);
        ZipArchiveEntry? manifesto = pacote.GetEntry("[Content_Types].xml");
        if (manifesto is null || manifesto.Length > TamanhoMaximoDoXmlLido || !TemEntrada(pacote, principal?.TrimStart('/')))
        {
            return VeredictoDoConteudo.Diverge;
        }

        return ConferirManifesto(manifesto, principal!, formato);
    }

    private static VeredictoDoConteudo ConferirManifesto(ZipArchiveEntry manifesto, string principal, FormatoDeArquivo formato)
    {
        bool tipoDeclarado = false;
        using Stream stream = manifesto.Open();
        using XmlReader leitor = LeitorSeguro(stream);
        while (leitor.Read())
        {
            if (leitor.NodeType != XmlNodeType.Element) { continue; }
            string? tipo = leitor.GetAttribute("ContentType");
            if (tipo is not null && (tipo.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase) || tipo.Contains("macrosheet", StringComparison.OrdinalIgnoreCase) || tipo.Contains("dialogsheet", StringComparison.OrdinalIgnoreCase))) { return VeredictoDoConteudo.ContemConteudoExecutavel; }
            tipoDeclarado |= TipoDeclaradoDaPartePrincipal(leitor, principal, tipo, formato);
        }

        return tipoDeclarado ? VeredictoDoConteudo.Valido : VeredictoDoConteudo.Diverge;
    }

    private static bool TipoDeclaradoDaPartePrincipal(XmlReader leitor, string principal, string? tipo, FormatoDeArquivo formato) =>
        leitor.LocalName == "Override"
        && string.Equals(leitor.GetAttribute("PartName"), principal, StringComparison.OrdinalIgnoreCase)
        && string.Equals(tipo, formato == FormatoDeArquivo.Docx ? ContentTypeDoDocumentoPrincipalDocx
            : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml", StringComparison.Ordinal);

    /// <summary>O nome da parte que a relação <c>officeDocument</c> do pacote aponta, com a barra inicial; nulo sem ela.</summary>
    private static string? ParteDoDocumentoPrincipal(ZipArchive pacote)
    {
        ZipArchiveEntry? relacoes = pacote.GetEntry("_rels/.rels");
        if (relacoes is null || relacoes.Length > TamanhoMaximoDoXmlLido)
        {
            return null;
        }

        using Stream stream = relacoes.Open();
        using XmlReader leitor = LeitorSeguro(stream);
        return LerAlvoDoDocumentoPrincipal(leitor);
    }

    private static string? LerAlvoDoDocumentoPrincipal(XmlReader leitor)
    {
        while (leitor.Read())
        {
            if (AlvoDoDocumentoPrincipal(leitor) is { } alvo)
            {
                return "/" + alvo.TrimStart('/');
            }
        }

        return null;
    }

    private static string? AlvoDoDocumentoPrincipal(XmlReader leitor) =>
        leitor.NodeType == XmlNodeType.Element && leitor.LocalName == "Relationship"
        && (leitor.GetAttribute("Type")?.EndsWith("/officeDocument", StringComparison.Ordinal) ?? false)
        && leitor.GetAttribute("Target") is { Length: > 0 } alvo ? alvo : null;

    /// <summary>
    /// Se o pacote tem a entrada — as partes obrigatórias têm de existir, senão o pacote truncado
    /// ou montado só com os metadados passaria. O conteúdo delas não é lido inteiro: descomprimido,
    /// ele pode ser muito maior que o arquivo enviado.
    /// </summary>
    private static bool TemEntrada(ZipArchive pacote, string? nome) =>
        nome is not null && pacote.Entries.Any(e => string.Equals(e.FullName, nome, StringComparison.OrdinalIgnoreCase));

    private static XmlReader LeitorSeguro(Stream stream) =>
        XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });

    /// <summary>
    /// A especificação OpenDocument exige a entrada <c>mimetype</c> como a primeira do pacote, sem
    /// compressão, com o tipo do documento — é ela que distingue o texto da planilha —, e as
    /// entradas <c>content.xml</c> e <c>META-INF/manifest.xml</c>. Macros vivem nos diretórios
    /// <c>Basic/</c> e <c>Scripts/</c>.
    /// </summary>
    private static VeredictoDoConteudo ValidarOpenDocument(ZipArchive pacote, byte[] conteudo, FormatoDeArquivo formato)
    {
        if (pacote.Entries.Any(static entrada => entrada.FullName.StartsWith("Basic/", StringComparison.Ordinal) || entrada.FullName.StartsWith("Scripts/", StringComparison.Ordinal)))
        {
            return VeredictoDoConteudo.ContemConteudoExecutavel;
        }

        if (!TemEntrada(pacote, "content.xml") || !TemEntrada(pacote, "META-INF/manifest.xml")
            || !PrimeiraEntradaEhOMimetypeDoTipo(conteudo, FormatosDeArquivo.TipoDeMidia(formato)))
        {
            return VeredictoDoConteudo.Diverge;
        }

        return ConteudoExecutavelOpenDocument.Contem(pacote) ? VeredictoDoConteudo.ContemConteudoExecutavel : VeredictoDoConteudo.Valido;
    }

    private static bool PrimeiraEntradaEhOMimetypeDoTipo(byte[] conteudo, string tipoDeMidia)
    {
        const int inicioDoNome = 30;
        if (conteudo.Length < inicioDoNome) { return false; }
        byte[] tipoEsperado = Encoding.ASCII.GetBytes(tipoDeMidia);
        uint tamanho = BinaryPrimitives.ReadUInt32LittleEndian(conteudo.AsSpan(18));
        int tamanhoDoNome = BinaryPrimitives.ReadUInt16LittleEndian(conteudo.AsSpan(26));
        int tamanhoDoExtra = BinaryPrimitives.ReadUInt16LittleEndian(conteudo.AsSpan(28));
        int inicioDosDados = inicioDoNome + tamanhoDoNome + tamanhoDoExtra;
        return tamanho == tipoEsperado.Length && conteudo.Length >= inicioDosDados + tipoEsperado.Length
            && conteudo.AsSpan(inicioDoNome, tamanhoDoNome).SequenceEqual("mimetype"u8)
            && conteudo.AsSpan(inicioDosDados, tipoEsperado.Length).SequenceEqual(tipoEsperado);
    }
}
