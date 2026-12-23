namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class CertificadosOficiaisTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    private static readonly DateTimeOffset Instante = AutoridadeCertificadoraDeTeste.Instante;

    private readonly CertificadosOficiais _oficiais = new([autoridade.Raiz], [autoridade.Intermediaria]);
    private readonly CertificadosOficiais _semIntermediarias = new([autoridade.Raiz], []);

    [Fact(DisplayName = "O certificado de pessoa emitido por uma cadeia aceita não tem recusa")]
    public void CadeiaAceita_SemRecusa() => Conferir(autoridade.CertificadoDePessoa()).Should().Be(ResultadoDoCertificado.Aceito);

    [Fact(DisplayName = "Duas conferências seguidas do mesmo certificado, com as mesmas cadeias, dão o mesmo resultado")]
    public void DuasConferenciasSeguidas_DaoOMesmoResultado()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();

        _oficiais.Conferir(certificado, [autoridade.Intermediaria], Instante).FoiAceito.Should().BeTrue();
        _oficiais.Conferir(certificado, [autoridade.Intermediaria], Instante).FoiAceito.Should().BeTrue();
        certificado.Subject.Should().NotBeEmpty();
    }

    [Fact(DisplayName = "A intermediária enviada na assinatura completa o caminho até a raiz aceita")]
    public void IntermediariaEnviada_CompletaOCaminho()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();

        Recusas(_semIntermediarias, certificado).Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
        _semIntermediarias.Conferir(certificado, [autoridade.Intermediaria], Instante).FoiAceito.Should().BeTrue();
    }

    [Fact(DisplayName = "O caminho pode ter duas intermediárias acima do certificado da pessoa")]
    public void DuasIntermediarias_SemRecusa()
    {
        using X509Certificate2 certificado = new CertificadoBuilder().EmitidoPor(autoridade.SegundaIntermediaria).Build();
        CertificadosOficiais oficiais = new([autoridade.Raiz], [autoridade.Intermediaria, autoridade.SegundaIntermediaria]);

        Recusas(oficiais, certificado).Should().BeEmpty();
        Recusas(_oficiais, certificado).Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
    }

    [Fact(DisplayName = "O certificado autoassinado está fora das cadeias aceitas")]
    public void Autoassinado_ForaDasCadeias() =>
        Conferir(new CertificadoBuilder().Autoassinado()).Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);

    [Fact(DisplayName = "A autoridade com os mesmos nomes das oficiais e outra chave está fora das cadeias aceitas")]
    public void MesmosNomesEOutraChave_ForaDasCadeias()
    {
        using AutoridadeCertificadoraDeTeste copia = new();
        using X509Certificate2 certificado = copia.CertificadoDePessoa().Build();
        copia.Raiz.Subject.Should().Be(autoridade.Raiz.Subject);

        _oficiais.Conferir(certificado, [copia.Intermediaria, copia.Raiz], Instante)
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
    }

    [Fact(DisplayName = "Nenhuma raiz instalada no sistema operacional dá confiança")]
    public void RaizesDoSistemaOperacional_ForaDasCadeias()
    {
        using X509Store sistema = new(StoreName.Root, StoreLocation.LocalMachine, OpenFlags.ReadOnly);
        X509Certificate2Collection raizes = sistema.Certificates;

        raizes.Should().NotBeEmpty("sem raiz instalada na máquina, este teste não prova nada");
        raizes.Select(raiz => Recusas(_oficiais, raiz))
            .Should().NotContain(recusas => !recusas.Contains(RecusaDoCertificado.ForaDasCadeiasAceitas));
    }

    [Fact(DisplayName = "O certificado que falta no caminho não é baixado do endereço que o certificado indica")]
    public void EnderecoDaIntermediaria_NaoEConsultado()
    {
        using TcpListener servidor = new(IPAddress.Loopback, 0);
        servidor.Start();
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa()
            .ComEnderecoDoEmissor($"http://{servidor.LocalEndpoint}/intermediaria.cer").Build();

        Recusas(_semIntermediarias, certificado).Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);
        servidor.Pending().Should().BeFalse();
    }

    [Fact(DisplayName = "O certificado de autoridade não assina documento")]
    public void CertificadoDeAutoridade_UsoIncompativel() =>
        Conferir(autoridade.CertificadoDePessoa().DeAutoridade())
            .Recusas.Should().Equal(RecusaDoCertificado.UsoIncompativelComAssinatura);

    [Fact(DisplayName = "O certificado que não diz se é de autoridade é aceito")]
    public void SemRestricoesBasicas_SemRecusa() =>
        Conferir(autoridade.CertificadoDePessoa().SemRestricoesBasicas()).FoiAceito.Should().BeTrue();

    [Theory(DisplayName = "A chave precisa servir para assinatura digital ou não repúdio")]
    [InlineData(X509KeyUsageFlags.DigitalSignature, true)]
    [InlineData(X509KeyUsageFlags.NonRepudiation, true)]
    [InlineData(X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation | X509KeyUsageFlags.KeyEncipherment, true)]
    [InlineData(X509KeyUsageFlags.KeyEncipherment | X509KeyUsageFlags.DataEncipherment, false)]
    public void UsoDaChave_PrecisaPermitirAssinatura(X509KeyUsageFlags uso, bool aceito) =>
        Conferir(autoridade.CertificadoDePessoa().ComUsoDaChave(uso))
            .Recusas.Should().Equal(aceito ? [] : [RecusaDoCertificado.UsoIncompativelComAssinatura]);

    [Fact(DisplayName = "O certificado que não declara o uso da chave é aceito")]
    public void SemUsoDaChave_SemRecusa() =>
        Conferir(autoridade.CertificadoDePessoa().SemUsoDaChave()).FoiAceito.Should().BeTrue();

    [Fact(DisplayName = "O uso estendido da chave não é avaliado: o de servidor da internet é aceito")]
    public void UsoEstendidoDeServidor_SemRecusa() =>
        Conferir(autoridade.CertificadoDePessoa().ComUsoEstendido("1.3.6.1.5.5.7.3.1")).FoiAceito.Should().BeTrue();

    [Fact(DisplayName = "Todas as recusas independentes saem juntas, na ordem das conferências")]
    public void TodasAsRecusas_SaemJuntasENaOrdem()
    {
        using X509Certificate2 certificado =
            new CertificadoBuilder().Autoassinado().DeAutoridade().ValidoAte(Instante.AddHours(1)).Build();

        _oficiais.Conferir(certificado, [], Instante.AddHours(2)).Recusas.Should().Equal(
            RecusaDoCertificado.ForaDasCadeiasAceitas,
            RecusaDoCertificado.ForaDaValidade,
            RecusaDoCertificado.UsoIncompativelComAssinatura);
    }

    [Fact(DisplayName = "O certificado com o uso da chave ilegível está fora das cadeias, sem exceção")]
    public void UsoDaChaveIlegivel_ForaDasCadeias() => ConferirComCaminhoQueLanca(autoridade.CertificadoDePessoa().ComUsoDaChaveIlegivel())
        .Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);

    [Fact(DisplayName = "O certificado que diz de forma ilegível se é de autoridade está fora das cadeias, sem exceção")]
    public void RestricoesBasicasIlegiveis_ForaDasCadeias() =>
        ConferirComCaminhoQueLanca(autoridade.CertificadoDePessoa().ComRestricoesBasicasIlegiveis())
            .Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas);

    [Fact(DisplayName = "A exceção que não é de criptografia, ao montar o caminho, sobe: é falha do servidor")]
    public void ExcecaoDeOutroTipoAoMontarOCaminho_Sobe()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();
        CertificadosOficiais comCaminhoQueLanca = ComCaminhoQueLanca();

        FluentActions.Invoking(() => comCaminhoQueLanca.Conferir(certificado, [], Instante)).Should().ThrowExactly<NullReferenceException>();
    }

    private static IReadOnlyList<RecusaDoCertificado> Recusas(CertificadosOficiais oficiais, X509Certificate2 certificado) =>
        oficiais.Conferir(certificado, [], Instante).Recusas;

    private ResultadoDoCertificado Conferir(CertificadoBuilder pessoa)
    {
        using X509Certificate2 certificado = pessoa.Build();

        return _oficiais.Conferir(certificado, [], Instante);
    }

    private IReadOnlyList<RecusaDoCertificado> ConferirComCaminhoQueLanca(CertificadoBuilder pessoa)
    {
        using X509Certificate2 certificado = pessoa.Build();

        return Recusas(ComCaminhoQueLanca(), certificado);
    }

    /// <summary>A intermediária descartada faz o .NET falhar ao montar o caminho, como numa falha do servidor.</summary>
    private CertificadosOficiais ComCaminhoQueLanca()
    {
        X509Certificate2 descartada = X509CertificateLoader.LoadCertificate(autoridade.Intermediaria.RawData);
        descartada.Dispose();

        return new CertificadosOficiais([autoridade.Raiz], [descartada]);
    }
}
