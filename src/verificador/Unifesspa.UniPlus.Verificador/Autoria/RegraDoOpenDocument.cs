namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Collections.Frozen;
using System.Xml;

using static Unifesspa.UniPlus.Verificador.Autoria.AutoriaNaoRetiradaException;
using static Unifesspa.UniPlus.Verificador.Autoria.CausaDaAutoriaNaoRetirada;

/// <summary>
/// A autoria nas partes em XML do ODT e do ODS: os metadados, em que só fica uma lista permitida, e quem fez cada anotação e
/// cada alteração registrada.
/// </summary>
internal sealed class RegraDoOpenDocument : RegraDeAutoria
{
    private const string Raiz = "urn:oasis:names:tc:opendocument:xmlns:";
    private const string Documento = Raiz + "office:1.0";
    private const string Metadados = Raiz + "meta:1.0";
    private const string Textos = Raiz + "text:1.0";
    private const string ExtensaoDoLibreOffice = "urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0";
    private const string DublinCore = "http://purl.org/dc/elements/1.1/";
    private const string Ligacao = "http://www.w3.org/1999/xlink";

    private const int ForaDoElemento = -1;

    private static readonly NomeXml QuemFez = new(DublinCore, "creator");
    private static readonly NomeXml BlocoDeMetadados = new(Documento, "meta");
    private static readonly NomeXml Anotacao = new(Documento, "annotation");
    private static readonly NomeXml NomeDoArquivo = new(Textos, "file-name");
    private static readonly NomeXml ObjetoDeOutroPrograma = new(Raiz + "drawing:1.0", "object-ole");

    // O programa que gerou fica porque quem abre o arquivo decide por ele como compor a página.
    private static readonly FrozenSet<NomeXml> MetadadosQueFicam =
    [
        new(DublinCore, "title"), new(DublinCore, "subject"), new(DublinCore, "language"), new(DublinCore, "date"),
        new(Metadados, "creation-date"), new(Metadados, "print-date"), new(Metadados, "editing-cycles"),
        new(Metadados, "editing-duration"), new(Metadados, "document-statistic"), new(Metadados, "generator"),
    ];

    private static readonly FrozenSet<NomeXml> Iniciais =
    [
        new(Metadados, "creator-initials"), new(ExtensaoDoLibreOffice, "sender-initials"), new(Textos, "sender-initials"),
    ];

    private static readonly FrozenSet<string> CamposQueMostramAutoria =
    [
        "initial-creator", "creator", "printed-by", "author-name", "author-initials", "user-defined", "description", "keywords",
        "template-name",
    ];

    private static readonly FrozenSet<string> NomesDeArquivoSemPasta = ["name", "name-and-extension"];

    private static readonly FrozenSet<NomeXml> LeiturasDeOutroPrograma =
        [new(Documento, "dde-source"), new(Textos, "dde-connection-decl")];

    private int _nivelDosMetadados = ForaDoElemento;
    private int _nivelDaAnotacao = ForaDoElemento;
    private bool _mostraQuemUsa;

    public override TratamentoDoElemento Tratar(XmlReader elemento)
    {
        NomeXml nome = NomeXml.De(elemento);
        if (Sai(nome, elemento))
        {
            return TratamentoDoElemento.Retirar;
        }

        Recusar(nome);
        ConferirCampo(nome, elemento);
        _mostraQuemUsa = MostraQuemUsa(nome);
        _nivelDosMetadados = NivelDe(BlocoDeMetadados, _nivelDosMetadados, nome, elemento.Depth);
        _nivelDaAnotacao = NivelDe(Anotacao, _nivelDaAnotacao, nome, elemento.Depth);

        return nome == QuemFez || _mostraQuemUsa ? TratamentoDoElemento.TratarTexto : TratamentoDoElemento.Copiar;
    }

    public override string? Atributo(XmlReader atributo)
    {
        string valor = atributo.Value;
        VinculoComArquivo.RecusarNaFormula(valor);
        if (NomeXml.De(atributo) == new NomeXml(Ligacao, "href"))
        {
            VinculoComArquivo.RecusarForaDoPacoteOdf(valor);
        }

        return valor;
    }

    // O programa volta a preencher o campo com os dados de quem abre o arquivo; o texto gravado pode ser de quem o criou.
    public override string Texto(string atual) => _mostraQuemUsa ? string.Empty : SemNome(atual);

    private static void Recusar(NomeXml nome)
    {
        Exigir(nome != ObjetoDeOutroPrograma, ConteudoIncorporado);
        Exigir(!LeiturasDeOutroPrograma.Contains(nome), VinculoComOutroArquivo);
        Exigir(nome.Espaco != Textos || !CamposQueMostramAutoria.Contains(nome.Local), CampoQueMostraAutoria);
    }

    // O campo fixo não volta a ser preenchido: sem o texto, o documento mudaria sem aviso.
    private static void ConferirCampo(NomeXml nome, XmlReader campo)
    {
        Exigir(!MostraQuemUsa(nome) || campo.GetAttribute("fixed", Textos) != "true", CampoQueMostraAutoria);
        Exigir(
            nome != NomeDoArquivo || NomesDeArquivoSemPasta.Contains(campo.GetAttribute("display", Textos) ?? string.Empty),
            CampoQueMostraAutoria);
    }

    // Os campos "sender-" trazem o cadastro de quem usa o programa: nome, telefone, endereço.
    private static bool MostraQuemUsa(NomeXml nome) =>
        nome.Espaco == Textos && nome.Local.StartsWith("sender-", StringComparison.Ordinal);

    private bool Sai(NomeXml nome, XmlReader elemento) =>
        (DentroDe(_nivelDosMetadados, elemento) && !MetadadosQueFicam.Contains(nome))
        || (DentroDe(_nivelDaAnotacao, elemento) && Iniciais.Contains(nome));

    private static bool DentroDe(int nivel, XmlReader elemento) => nivel != ForaDoElemento && elemento.Depth == nivel + 1;

    private static int NivelDe(NomeXml procurado, int nivelAtual, NomeXml nome, int nivel) =>
        nome == procurado ? nivel
        : nivel <= nivelAtual ? ForaDoElemento
        : nivelAtual;
}
