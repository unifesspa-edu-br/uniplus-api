namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class RaizesDosCertificadosOficiaisTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    [Fact(DisplayName = "Sem nenhuma raiz, as cadeias não podem ser criadas")]
    public void SemRaizes_Lanca() =>
        FluentActions.Invoking(() => new CertificadosOficiais([], [autoridade.Intermediaria]))
            .Should().Throw<ArgumentException>().WithMessage("É preciso ao menos uma raiz.*");

    [Theory(DisplayName = "A raiz RSA assinada com SHA-256, SHA-384 ou SHA-512 é aceita")]
    [InlineData("SHA256")]
    [InlineData("SHA384")]
    [InlineData("SHA512")]
    public void RaizRsa_EAceita(string resumo)
    {
        using X509Certificate2 raiz = AutoridadeCertificadoraDeTeste.RaizRsa(new HashAlgorithmName(resumo), RSASignaturePadding.Pkcs1);

        CriarCom(raiz).Should().NotThrow();
    }

    [Fact(DisplayName = "A raiz de curva elíptica é aceita")]
    public void RaizDeCurvaEliptica_EAceita()
    {
        using X509Certificate2 raiz = AutoridadeCertificadoraDeTeste.RaizDeCurvaEliptica();

        CriarCom(raiz).Should().NotThrow();
    }

    [Fact(DisplayName = "A raiz assinada com algoritmo não previsto é recusada com o motivo próprio e a impressão digital")]
    public void AlgoritmoNaoPrevisto_Lanca()
    {
        using X509Certificate2 raiz = AutoridadeCertificadoraDeTeste.RaizRsa(HashAlgorithmName.SHA256, RSASignaturePadding.Pss);

        CriarCom(raiz).Should().Throw<ArgumentException>()
            .WithMessage($"*{ImpressaoDigital(raiz)}*algoritmo não previsto: 1.2.840.113549.1.1.10.*");
    }

    [Fact(DisplayName = "A raiz emitida por outra autoridade não é aceita como raiz")]
    public void RaizEmitidaPorOutra_Lanca() => DeveRecusarPorNaoSerAutoassinada(autoridade.Intermediaria);

    [Fact(DisplayName = "A raiz assinada com a própria chave em nome de outro emissor não é aceita como raiz")]
    public void RaizComOutroEmissor_Lanca()
    {
        using X509Certificate2 raiz = autoridade.RaizComOutroEmissor();

        DeveRecusarPorNaoSerAutoassinada(raiz);
    }

    [Fact(DisplayName = "A raiz com emissor igual ao titular e assinatura que não é dela não é aceita como raiz")]
    public void RaizComAssinaturaTrocada_Lanca()
    {
        byte[] comOutraAssinatura = autoridade.Raiz.RawData;
        comOutraAssinatura[^1] ^= 0x01;
        using X509Certificate2 raiz = X509CertificateLoader.LoadCertificate(comOutraAssinatura);

        DeveRecusarPorNaoSerAutoassinada(raiz);
    }

    private static string ImpressaoDigital(X509Certificate2 raiz) => Convert.ToHexString(SHA256.HashData(raiz.RawData));

    /// <summary>A raiz em exame vem depois de uma válida: toda raiz é conferida, e não só a primeira.</summary>
    private Action CriarCom(X509Certificate2 raiz) => () => _ = new CertificadosOficiais([autoridade.Raiz, raiz], []);

    private void DeveRecusarPorNaoSerAutoassinada(X509Certificate2 raiz) =>
        CriarCom(raiz).Should().Throw<ArgumentException>().WithMessage($"*{ImpressaoDigital(raiz)} não é autoassinada.*");
}
