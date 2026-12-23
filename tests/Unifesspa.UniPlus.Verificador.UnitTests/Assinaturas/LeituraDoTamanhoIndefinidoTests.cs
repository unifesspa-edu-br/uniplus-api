namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>
/// O comportamento da biblioteca do .NET em que a conferência se apoia: a assinatura do gov.br chega com tamanho
/// indefinido e seguida de zeros até o fim do espaço reservado no PDF.
/// </summary>
public sealed class LeituraDoTamanhoIndefinidoTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    [Fact(DisplayName = "SignedCms lê e confere o bloco de tamanho indefinido seguido de 16.384 zeros")]
    public void SignedCms_TamanhoIndefinidoComSobraDeZeros_Confere()
    {
        SignedCms lido = Ler(BlocoCmsBuilder.Conteudo);

        lido.Invoking(cms => cms.CheckSignature(verifySignatureOnly: true)).Should().NotThrow();
        lido.SignerInfos.Count.Should().Be(1);
        lido.Certificates.Count.Should().Be(1);
    }

    [Fact(DisplayName = "SignedCms recusa o bloco de tamanho indefinido quando o conteúdo coberto mudou")]
    public void SignedCms_TamanhoIndefinidoComOutroConteudo_Recusa()
    {
        SignedCms lido = Ler([.. BlocoCmsBuilder.Conteudo, 0x20]);

        lido.Invoking(cms => cms.CheckSignature(verifySignatureOnly: true)).Should().Throw<CryptographicException>();
    }

    private SignedCms Ler(byte[] conteudoCoberto)
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();
        byte[] espaco = new BlocoCmsBuilder(certificado).Build();
        espaco.Should().StartWith([0x30, 0x80]);
        espaco[^16_386..].Should().OnlyContain(b => b == 0);
        SignedCms lido = new(new ContentInfo(conteudoCoberto), detached: true);
        lido.Decode(espaco);

        return lido;
    }
}
