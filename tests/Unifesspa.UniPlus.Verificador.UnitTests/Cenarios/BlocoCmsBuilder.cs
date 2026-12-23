namespace Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

/// <summary>
/// O espaço da assinatura no PDF, com o bloco CMS gerado pela própria biblioteca do .NET. Sem outra indicação, tem a forma
/// medida numa assinatura do gov.br: tamanho indefinido, 16.384 zeros de sobra e só o certificado de quem assina.
/// </summary>
internal sealed class BlocoCmsBuilder
{
    public const string Sha256 = "2.16.840.1.101.3.4.2.1";
    public const string Sha1 = "1.3.14.3.2.26";

    private const int ZerosDepoisDoBloco = 16_384;

    private readonly CmsSigner _assinante;
    private readonly List<X509Certificate2> _outrosAssinantes = [];
    private readonly List<X509Certificate2> _contraAssinantes = [];
    private readonly List<AsnEncodedData> _atributosNaoAssinados = [];
    private string _tipoDoConteudo = "1.2.840.113549.1.7.1";
    private bool _conteudoEmbutido;
    private bool _tamanhoDefinido;
    private bool _semAssinante;
    private byte[]? _sobra;
    private int? _tamanhoDoEspaco;

    public BlocoCmsBuilder(
        X509Certificate2 certificado, SubjectIdentifierType identificacao = SubjectIdentifierType.IssuerAndSerialNumber)
    {
        _assinante = AssinanteCom(certificado, identificacao);
        _assinante.SignedAttributes.Add(new Pkcs9SigningTime(AutoridadeCertificadoraDeTeste.Instante.UtcDateTime));
    }

    public static byte[] Conteudo => "%PDF-1.7 lista de teste"u8.ToArray();

    public BlocoCmsBuilder ComResumo(string identificador)
    {
        _assinante.DigestAlgorithm = new Oid(identificador);
        return this;
    }

    public BlocoCmsBuilder ComPreenchimentoPss()
    {
        _assinante.SignaturePadding = RSASignaturePadding.Pss;
        return this;
    }

    public BlocoCmsBuilder SemDataDeclarada()
    {
        _assinante.SignedAttributes.Remove(_assinante.SignedAttributes[0]);
        return this;
    }

    public BlocoCmsBuilder ComAtributo(string identificador, params byte[][] valores)
    {
        AsnEncodedDataCollection conjunto = [];
        foreach (byte[] valor in valores)
        {
            conjunto.Add(new AsnEncodedData(identificador, valor));
        }

        _assinante.SignedAttributes.Add(new CryptographicAttributeObject(new Oid(identificador), conjunto));
        return this;
    }

    public BlocoCmsBuilder ComAtributoNaoAssinado(string identificador, byte[] valor)
    {
        _atributosNaoAssinados.Add(new AsnEncodedData(identificador, valor));
        return this;
    }

    public BlocoCmsBuilder ComOutrosCertificados(params X509Certificate2[] certificados)
    {
        _assinante.Certificates.AddRange(certificados);
        return this;
    }

    public BlocoCmsBuilder SemOCertificadoDeQuemAssina()
    {
        _assinante.IncludeOption = X509IncludeOption.None;
        return this;
    }

    public BlocoCmsBuilder ComOutroAssinante(X509Certificate2 certificado)
    {
        _outrosAssinantes.Add(certificado);
        return this;
    }

    public BlocoCmsBuilder SemAssinante()
    {
        _semAssinante = true;
        return this;
    }

    public BlocoCmsBuilder ComContraAssinatura(X509Certificate2 certificado)
    {
        _contraAssinantes.Add(certificado);
        return this;
    }

    public BlocoCmsBuilder ComTipoDoConteudo(string identificador)
    {
        _tipoDoConteudo = identificador;
        return this;
    }

    public BlocoCmsBuilder ComConteudoEmbutido()
    {
        _conteudoEmbutido = true;
        return this;
    }

    public BlocoCmsBuilder ComSobra(params byte[] sobra)
    {
        _sobra = sobra;
        return this;
    }

    public BlocoCmsBuilder ComTamanhoDefinidoEmEspacoDe(int bytes)
    {
        (_tamanhoDefinido, _tamanhoDoEspaco) = (true, bytes);
        return this;
    }

    public byte[] Build()
    {
        byte[] definido = Assinar().Encode();
        byte[] bloco = _tamanhoDefinido ? definido : ComTamanhoIndefinido(definido, niveis: 4);
        byte[] sobra = _sobra ?? new byte[_tamanhoDoEspaco - bloco.Length ?? ZerosDepoisDoBloco];

        return [.. bloco, .. sobra];
    }

    private static CmsSigner AssinanteCom(
        X509Certificate2 certificado, SubjectIdentifierType identificacao = SubjectIdentifierType.IssuerAndSerialNumber) =>
        new(identificacao, certificado) { DigestAlgorithm = new Oid(Sha256), IncludeOption = X509IncludeOption.EndCertOnly };

    private SignedCms Assinar()
    {
        SignedCms bloco = new(new ContentInfo(new Oid(_tipoDoConteudo), Conteudo), detached: !_conteudoEmbutido);
        bloco.ComputeSignature(_assinante);
        _outrosAssinantes.ForEach(outro => bloco.ComputeSignature(AssinanteCom(outro)));
        _contraAssinantes.ForEach(outro => bloco.SignerInfos[0].ComputeCounterSignature(AssinanteCom(outro)));
        _atributosNaoAssinados.ForEach(bloco.SignerInfos[0].AddUnsignedAttribute);
        if (_semAssinante)
        {
            bloco.RemoveSignature(0);
        }

        return bloco;
    }

    /// <summary>
    /// Reescreve os níveis de fora do bloco com tamanho indefinido. O que está assinado, dentro dos certificados e dos
    /// dados do assinante, fica como estava.
    /// </summary>
    private static byte[] ComTamanhoIndefinido(ReadOnlyMemory<byte> elemento, int niveis)
    {
        AsnReader leitura = new(elemento, AsnEncodingRules.BER);
        if (niveis == 0 || !leitura.PeekTag().IsConstructed)
        {
            return elemento.ToArray();
        }

        IEnumerable<byte> reescritos = ElementosDe(leitura.PeekContentBytes())
            .SelectMany(interno => ComTamanhoIndefinido(interno, niveis - 1));

        return [elemento.Span[0], 0x80, .. reescritos, 0x00, 0x00];
    }

    private static IEnumerable<ReadOnlyMemory<byte>> ElementosDe(ReadOnlyMemory<byte> conteudo)
    {
        AsnReader leitura = new(conteudo, AsnEncodingRules.BER);
        while (leitura.HasData)
        {
            yield return leitura.ReadEncodedValue();
        }
    }
}
