namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Xml;

/// <summary>Os tipos declarados em <c>[Content_Types].xml</c>, por extensão e por parte.</summary>
internal sealed class TiposDasPartesDoOffice
{
    public const string Parte = "[Content_Types].xml";

    private const string Espaco = "http://schemas.openxmlformats.org/package/2006/content-types";

    private readonly Dictionary<string, string> _porExtensao = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _porParte = new(StringComparer.OrdinalIgnoreCase);

    public static readonly NomeXml Raiz = new(Espaco, "Types");
    public static readonly NomeXml TipoDeUmaParte = new(Espaco, "Override");

    /// <exception cref="AutoriaNaoRetiradaException">Quando o pacote não declara os tipos.</exception>
    public TiposDasPartesDoOffice(PacoteDoDocumento pacote)
    {
        using XmlReader leitor = pacote.LerXml(Parte);
        while (leitor.Read())
        {
            string tipo = leitor.GetAttribute("ContentType") ?? string.Empty;
            _porExtensao[leitor.GetAttribute("Extension") ?? string.Empty] = tipo;
            _porParte[NomeDaParte(leitor)] = tipo;
        }
    }

    public static string NomeDaParte(XmlReader tipo) => (tipo.GetAttribute("PartName") ?? string.Empty).TrimStart('/');

    /// <summary>
    /// Diz se a parte se lê como XML. A imagem SVG fica fora, como as demais imagens; o desenho VML também, porque o Excel o
    /// grava com marcas que não fecham.
    /// </summary>
    public bool EmXml(ParteDoPacote parte) =>
        parte.Tamanho > 0
        && (parte.TemExtensao(".xml")
            || parte.TemExtensao(RelacoesDoOffice.Extensao)
            || (TipoDe(parte.Nome) is { } tipo
                && tipo.EndsWith("xml", StringComparison.OrdinalIgnoreCase)
                && !tipo.StartsWith("image/", StringComparison.OrdinalIgnoreCase)));

    private string? TipoDe(string parte) =>
        _porParte.GetValueOrDefault(parte) ?? _porExtensao.GetValueOrDefault(Path.GetExtension(parte).TrimStart('.'));
}
