namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class ChaveDaAssinaturaDigitalTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    private static readonly byte[] SemParametros = [0x05, 0x00];

    [Theory(DisplayName = "Chave RSA menor que 2048 bits não é aceita")]
    [InlineData(1024)]
    [InlineData(2040)]
    public void ChaveRsaPequena_NaoEIntegra(int bits) =>
        Conferir(() => RSA.Create(bits)).Defeitos.Should().Equal(DefeitoDaAssinatura.ChaveNaoAceita);

    [Fact(DisplayName = "Assinatura RSA com preenchimento PSS é aceita")]
    public void PreenchimentoPss_EIntegra()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();

        AssinaturaDigital.Conferir(new BlocoCmsBuilder(certificado).ComPreenchimentoPss().Build(), BlocoCmsBuilder.Conteudo)
            .EstaIntegra.Should().BeTrue();
    }

    [Fact(DisplayName = "Curva elíptica de 256 bits é aceita")]
    public void CurvaElipticaDe256Bits_EIntegra() =>
        Conferir(static () => ECDsa.Create(ECCurve.NamedCurves.nistP256)).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "Curva elíptica menor que 256 bits não é aceita")]
    public void CurvaElipticaPequena_NaoEIntegra() =>
        Conferir(static () => ECDsa.Create(ECCurve.CreateFromFriendlyName("nistP224")))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.ChaveNaoAceita);

    [Fact(DisplayName = "Chave DSA não é aceita, sem exceção")]
    public void ChaveDsa_NaoEIntegra()
    {
        using DSA chave = DSA.Create(2048);

        ConferirSoComAChavePublica(new PublicKey(chave)).Should().Be((DefeitoDaAssinatura.ChaveNaoAceita, null));
    }

    [Fact(DisplayName = "Chave ML-DSA, de tipo que a regra não aceita, é recusada sem exceção")]
    public void ChaveMlDsa_NaoEIntegra() =>
        ConferirSoComAChavePublica(Chave("2.16.840.1.101.3.4.3.17", RandomNumberGenerator.GetBytes(1312)))
            .Should().Be((DefeitoDaAssinatura.ChaveNaoAceita, null));

    [Fact(DisplayName = "Chave RSA que a plataforma não consegue ler é chave não aceita, e não bloco ilegível")]
    public void ChaveIlegivel_NaoEIntegra() =>
        ConferirSoComAChavePublica(Chave("1.2.840.113549.1.1.1", [0xFF]))
            .Should().Be((DefeitoDaAssinatura.ChaveNaoAceita, nameof(CryptographicException)));

    private static PublicKey Chave(string identificador, byte[] valor)
    {
        Oid tipo = new(identificador);

        return new PublicKey(tipo, new AsnEncodedData(tipo, SemParametros), new AsnEncodedData(tipo, valor));
    }

    private ResultadoDaAssinaturaDigital Conferir(Func<AsymmetricAlgorithm> gerarChave)
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ComChave(gerarChave).Build();

        return AssinaturaDigital.Conferir(new BlocoCmsBuilder(certificado).Build(), BlocoCmsBuilder.Conteudo);
    }

    private (DefeitoDaAssinatura Defeito, string? TipoDaExcecao) ConferirSoComAChavePublica(PublicKey chave)
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ComSoAChavePublica(chave).Build();
        ResultadoDaAssinaturaDigital resultado = AssinaturaDigital.Conferir(
            new BlocoCmsEscritoBuilder(certificado).Build(), BlocoCmsBuilder.Conteudo);

        return (resultado.Defeitos.Should().ContainSingle().Which, resultado.TipoDaExcecao);
    }
}
