namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>
/// O certificado fora do padrão é recusado sem exceção, e a mesma instância continua a conferir os demais certificados.
/// </summary>
public sealed class CertificadosForaDoPadraoTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    private static readonly DateTimeOffset Instante = AutoridadeCertificadoraDeTeste.Instante;

    private readonly CertificadosOficiais _oficiais = new([autoridade.Raiz], [autoridade.Intermediaria]);

    [Theory(DisplayName = "O certificado delegado não é aceito, com ou sem nome alternativo")]
    [InlineData(true)]
    [InlineData(false)]
    public void CertificadoDelegado_ForaDasCadeias(bool comNomeAlternativo)
    {
        CertificadoBuilder pessoa = autoridade.CertificadoDePessoa().ComDelegacao();

        ResultadoDoCertificado resultado = Conferir(comNomeAlternativo ? pessoa : pessoa.SemNomeAlternativo());

        resultado.Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
        resultado.TipoDaExcecao.Should().Be(nameof(CryptographicException));
        DeveContinuarAceitando();
    }

    [Fact(DisplayName = "O caminho que não se consegue montar não esconde o uso incompatível da chave")]
    public void CertificadoDelegadoComOutroUso_RecebeAsDuasRecusas() =>
        Conferir(autoridade.CertificadoDePessoa().ComDelegacao().ComUsoDaChave(X509KeyUsageFlags.KeyEncipherment))
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas, RecusaDoCertificado.UsoIncompativelComAssinatura);

    [Fact(DisplayName = "As outras recusas não trazem tipo de exceção")]
    public void OutrasRecusas_SemTipoDaExcecao()
    {
        Conferir(new CertificadoBuilder().Autoassinado()).TipoDaExcecao.Should().BeNull();
        Conferir(autoridade.CertificadoDePessoa().ComUsoDaChaveIlegivel()).TipoDaExcecao.Should().BeNull();
        ResultadoDoCertificado.Aceito.TipoDaExcecao.Should().BeNull();
    }

    [Fact(DisplayName = "O certificado delegado enviado junto não interrompe a conferência de quem assinou")]
    public void CertificadoDelegadoEnviadoJunto_NaoInterrompe()
    {
        using X509Certificate2 delegado = autoridade.CertificadoDePessoa().ComDelegacao().Build();

        Conferir(autoridade.CertificadoDePessoa(), delegado).Should().Be(ResultadoDoCertificado.Aceito);
        Conferir(new CertificadoBuilder().Autoassinado(), delegado)
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
        DeveContinuarAceitando();
    }

    [Fact(DisplayName = "A curva elíptica descrita por parâmetros, e não pelo nome, está fora das cadeias aceitas")]
    public void CurvaElipticaPorParametros_ForaDasCadeias()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ComSoAChavePublica(CurvaPorParametros()).Build();

        ResultadoDoCertificado resultado = _oficiais.Conferir(certificado, [], Instante);

        certificado.GetKeyAlgorithmParameters().Should().StartWith([0x30]);
        resultado.Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
        resultado.TipoDaExcecao.Should().Be(nameof(CryptographicException));
        DeveContinuarAceitando();
    }

    private static PublicKey CurvaPorParametros()
    {
        using ECDsa nomeada = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using ECDsa porParametros = ECDsa.Create(nomeada.ExportExplicitParameters(includePrivateParameters: false));

        return new PublicKey(porParametros);
    }

    private ResultadoDoCertificado Conferir(CertificadoBuilder pessoa, params X509Certificate2[] enviados)
    {
        using X509Certificate2 certificado = pessoa.Build();

        return _oficiais.Conferir(certificado, enviados, Instante);
    }

    private void DeveContinuarAceitando() =>
        Conferir(autoridade.CertificadoDePessoa()).Should().Be(ResultadoDoCertificado.Aceito);
}
