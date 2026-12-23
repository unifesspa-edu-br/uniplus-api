namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class AtributosDaAssinaturaDigitalTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>, IDisposable
{
    private const string IdentificacaoDoCertificado = "1.2.840.113549.1.9.16.2.47";
    private const string IdentificacaoAntiga = "1.2.840.113549.1.9.16.2.12";
    private const string AtributoDeFabricante = "1.2.840.113583.1.1.8";

    private readonly X509Certificate2 _certificado = autoridade.CertificadoDePessoa().Build();

    public void Dispose() => _certificado.Dispose();

    [Fact(DisplayName = "Assinatura sem atributos assinados não é aceita, e só isso é dito dos atributos")]
    public void SemAtributosAssinados_NaoEIntegra() =>
        Conferir(Bloco().SemDataDeclarada()).Defeitos.Should().Equal(DefeitoDaAssinatura.AtributosAssinadosAusentes);

    [Fact(DisplayName = "Sem a data declarada e com atributo de fabricante, a assinatura é íntegra")]
    public void SemDataEComAtributoDeFabricante_EIntegra()
    {
        byte[] espaco = Bloco().SemDataDeclarada().ComAtributo(AtributoDeFabricante, [0x30, 0x00]).Build();
        SignedCms lido = new();
        lido.Decode(espaco);

        lido.SignerInfos[0].SignedAttributes.Cast<CryptographicAttributeObject>().Select(static a => a.Oid.Value)
            .Should().BeEquivalentTo("1.2.840.113549.1.9.3", "1.2.840.113549.1.9.4", AtributoDeFabricante);
        AssinaturaDigital.Conferir(espaco, BlocoCmsBuilder.Conteudo).EstaIntegra.Should().BeTrue();
    }

    [Fact(DisplayName = "O bloco escrito campo a campo, com um só tipo de conteúdo, é íntegro")]
    public void UmTipoDoConteudo_EIntegra() =>
        ConferirComTipos(BlocoCmsEscritoBuilder.DadosComuns).EstaIntegra.Should().BeTrue();

    [Theory(DisplayName = "O tipo do conteúdo ausente, repetido ou diferente do bloco não é aceito")]
    [InlineData]
    [InlineData(BlocoCmsEscritoBuilder.DadosComuns, BlocoCmsEscritoBuilder.DadosComuns)]
    [InlineData(BlocoCmsEscritoBuilder.DadosAssinados)]
    public void TipoDoConteudoForaDaRegra_NaoEIntegra(params string[] tipos) =>
        ConferirComTipos(tipos).Defeitos.Should().Equal(DefeitoDaAssinatura.TipoDoConteudoInvalido);

    [Fact(DisplayName = "O bloco que não é de dados comuns não é aceito, mesmo com o atributo de dados comuns")]
    public void BlocoDeOutroTipoComAtributoDeDadosComuns_NaoEIntegra()
    {
        byte[] espaco = new BlocoCmsEscritoBuilder(_certificado).ComTipoDoBloco(BlocoCmsEscritoBuilder.DadosAssinados).Build();

        AssinaturaDigital.Conferir(espaco, BlocoCmsBuilder.Conteudo)
            .Defeitos.Should().Equal(DefeitoDaAssinatura.TipoDoConteudoInvalido);
    }

    [Fact(DisplayName = "O bloco que não é de dados comuns não é aceito, mesmo com o atributo igual a ele")]
    public void BlocoDeOutroTipo_NaoEIntegra() =>
        Conferir(Bloco().ComTipoDoConteudo("1.2.840.113549.1.9.16.1.4"))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.TipoDoConteudoInvalido);

    [Theory(DisplayName = "O tipo do conteúdo malformado torna o bloco ilegível, sem exceção")]
    [InlineData(new byte[] { 0x04, 0x01, 0x00 })]
    [InlineData(new byte[] { 0x06, 0x01, 0x80 })]
    public void TipoDoConteudoMalformado_BlocoIlegivel(byte[] valor)
    {
        byte[] espaco = new BlocoCmsEscritoBuilder(_certificado).ComTipoDoConteudoMalformado(valor).Build();

        ResultadoDaAssinaturaDigital resultado = AssinaturaDigital.Conferir(espaco, BlocoCmsBuilder.Conteudo);

        resultado.Defeitos.Should().Equal(DefeitoDaAssinatura.BlocoIlegivel);
        resultado.TipoDaExcecao.Should().Be(nameof(CryptographicException));
    }

    [Theory(DisplayName = "O atributo que identifica o certificado de quem assinou é aceito, com ou sem o algoritmo declarado")]
    [InlineData(null)]
    [InlineData("SHA256")]
    [InlineData("SHA384")]
    [InlineData("SHA512")]
    public void AtributoDoProprioCertificado_EIntegra(string? resumo) =>
        ConferirComIdentificacao(Lista(Identificacao(_certificado, resumo))).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "O atributo que identifica outro certificado não é aceito")]
    public void AtributoDeOutroCertificado_NaoEIntegra() =>
        ConferirComIdentificacao(Lista(Identificacao(autoridade.Intermediaria)))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.AtributoIdentificaOutroCertificado);

    [Fact(DisplayName = "O certificado de quem assinou precisa ser o primeiro da lista do atributo")]
    public void AtributoComOutroPrimeiro_NaoEIntegra() =>
        ConferirComIdentificacao(Lista(Identificacao(autoridade.Intermediaria), Identificacao(_certificado)))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.AtributoIdentificaOutroCertificado);

    [Fact(DisplayName = "O atributo que identifica o certificado por resumo SHA-1 não é aceito")]
    public void AtributoComResumoSha1_NaoEIntegra() =>
        ConferirComIdentificacao(Lista(Identificacao(_certificado, "SHA1")))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.AtributoIdentificaOutroCertificado);

    [Fact(DisplayName = "O atributo com dois valores não é aceito, mesmo que os dois identifiquem o certificado")]
    public void AtributoComDoisValores_NaoEIntegra() =>
        ConferirComIdentificacao(Lista(Identificacao(_certificado)), Lista(Identificacao(_certificado, "SHA256")))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.AtributoIdentificaOutroCertificado);

    [Fact(DisplayName = "O atributo malformado torna o bloco ilegível, sem exceção")]
    public void AtributoMalformado_BlocoIlegivel()
    {
        ResultadoDaAssinaturaDigital resultado = ConferirComIdentificacao([0x04, 0x00]);

        resultado.Defeitos.Should().Equal(DefeitoDaAssinatura.BlocoIlegivel);
        resultado.TipoDaExcecao.Should().Be(nameof(AsnContentException));
    }

    [Fact(DisplayName = "O atributo antigo, que identifica o certificado só por SHA-1, é ignorado")]
    public void AtributoAntigo_EIgnorado() =>
        Conferir(Bloco().ComAtributo(IdentificacaoAntiga, Lista(Identificacao(autoridade.Intermediaria))))
            .EstaIntegra.Should().BeTrue();

    private static ResultadoDaAssinaturaDigital Conferir(BlocoCmsBuilder bloco) =>
        AssinaturaDigital.Conferir(bloco.Build(), BlocoCmsBuilder.Conteudo);

    private BlocoCmsBuilder Bloco() => new(_certificado);

    private ResultadoDaAssinaturaDigital ConferirComTipos(params string[] tipos) => AssinaturaDigital.Conferir(
        new BlocoCmsEscritoBuilder(_certificado).ComTiposDoConteudoAssinados(tipos).Build(), BlocoCmsBuilder.Conteudo);

    private ResultadoDaAssinaturaDigital ConferirComIdentificacao(params byte[][] valores) =>
        Conferir(Bloco().ComAtributo(IdentificacaoDoCertificado, valores));

    private static byte[] Lista(params byte[][] identificacoes) => EmSequencia(EmSequencia(identificacoes));

    private static byte[] Identificacao(X509Certificate2 certificado, string? resumo = null)
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        escrita.WriteOctetString(certificado.GetCertHash(new HashAlgorithmName(resumo ?? "SHA256")));
        if (resumo is null)
        {
            return EmSequencia(escrita.Encode());
        }

        AsnWriter algoritmo = new(AsnEncodingRules.DER);
        algoritmo.WriteObjectIdentifier(CryptoConfig.MapNameToOID(resumo)!);

        return EmSequencia(EmSequencia(algoritmo.Encode()), escrita.Encode());
    }

    private static byte[] EmSequencia(params byte[][] elementos)
    {
        AsnWriter escrita = new(AsnEncodingRules.DER);
        using (escrita.PushSequence())
        {
            Array.ForEach(elementos, elemento => escrita.WriteEncodedValue(elemento));
        }

        return escrita.Encode();
    }
}
