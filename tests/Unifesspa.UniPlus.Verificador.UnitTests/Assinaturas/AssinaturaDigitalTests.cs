namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Formats.Asn1;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class AssinaturaDigitalTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>, IDisposable
{
    private static readonly byte[] Conteudo = BlocoCmsBuilder.Conteudo;
    private static readonly byte[] OutroConteudo = "%PDF-1.7 lista trocada"u8.ToArray();

    private readonly X509Certificate2 _certificado = autoridade.CertificadoDePessoa().Build();

    public void Dispose() => _certificado.Dispose();

    [Fact(DisplayName = "A assinatura com a forma do gov.br é íntegra e entrega o certificado de quem assinou")]
    public void FormaDoGovBr_EIntegra()
    {
        ResultadoDaAssinaturaDigital resultado = Conferir(Bloco());

        resultado.Defeitos.Should().BeEmpty();
        resultado.EstaIntegra.Should().BeTrue();
        resultado.TipoDaExcecao.Should().BeNull();
        resultado.Assinatura!.CertificadoDeQuemAssinou.RawData.Should().Equal(_certificado.RawData);
        resultado.Assinatura.DemaisCertificados.Should().BeEmpty();
    }

    [Fact(DisplayName = "O bloco de tamanho definido num espaço curto, com pouca sobra de zeros, é íntegro")]
    public void TamanhoDefinidoEmEspacoCurto_EIntegra()
    {
        byte[] espaco = Bloco().ComTamanhoDefinidoEmEspacoDe(3_254).Build();

        espaco.Should().HaveCount(3_254).And.StartWith([0x30, 0x82]);
        AssinaturaDigital.Conferir(espaco, Conteudo).EstaIntegra.Should().BeTrue();
    }

    [Fact(DisplayName = "O assinante identificado pela chave, e não pelo emissor e número de série, é aceito")]
    public void AssinanteIdentificadoPelaChave_EIntegra() =>
        Conferir(new BlocoCmsBuilder(_certificado, SubjectIdentifierType.SubjectKeyIdentifier)).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "Os demais certificados do bloco são entregues à parte")]
    public void DemaisCertificados_SaoEntregues()
    {
        ResultadoDaAssinaturaDigital resultado = Conferir(Bloco().ComOutrosCertificados(autoridade.Intermediaria));

        resultado.Assinatura!.CertificadoDeQuemAssinou.RawData.Should().Equal(_certificado.RawData);
        resultado.Assinatura.DemaisCertificados.Should().ContainSingle()
            .Which.RawData.Should().Equal(autoridade.Intermediaria.RawData);
    }

    [Fact(DisplayName = "Dez certificados no bloco, contando o de quem assinou, são aceitos")]
    public void DezCertificados_EIntegra() => ConferirComOutrosCertificados(9).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "Onze certificados no bloco são recusados, sem outra conferência")]
    public void OnzeCertificados_NaoEIntegra() =>
        ConferirComOutrosCertificados(10, sobra: 0x01).Defeitos.Should().Equal(DefeitoDaAssinatura.CertificadosDemais);

    [Theory(DisplayName = "A sobra depois do bloco só pode ter zeros, do primeiro ao último byte")]
    [InlineData(0)]
    [InlineData(16_383)]
    public void SobraDiferenteDeZeros_NaoEIntegra(int posicao)
    {
        byte[] sobra = new byte[16_384];
        sobra[posicao] = 0x01;

        Conferir(Bloco().ComSobra(sobra)).Defeitos.Should().Equal(DefeitoDaAssinatura.SobraDiferenteDeZeros);
    }

    [Fact(DisplayName = "Um byte trocado no conteúdo coberto desfaz a assinatura, sem exceção a registrar")]
    public void UmByteTrocado_NaoCorresponde()
    {
        byte[] conteudoTrocado = [.. Conteudo];
        conteudoTrocado[^1] ^= 0x01;

        ResultadoDaAssinaturaDigital resultado = Conferir(Bloco(), conteudoTrocado);

        resultado.Defeitos.Should().Equal(DefeitoDaAssinatura.AssinaturaNaoCorresponde);
        resultado.TipoDaExcecao.Should().BeNull();
    }

    [Fact(DisplayName = "Dois assinantes no mesmo bloco não são aceitos")]
    public void DoisAssinantes_NaoEIntegra()
    {
        using X509Certificate2 outro = autoridade.CertificadoDePessoa().Build();

        Conferir(Bloco().ComOutroAssinante(outro))
            .Defeitos.Should().Equal(DefeitoDaAssinatura.QuantidadeDeAssinantesDiferenteDeUm);
    }

    [Fact(DisplayName = "Bloco só com certificados, sem assinante, não é aceito")]
    public void SemAssinante_NaoEIntegra() =>
        Conferir(Bloco().SemAssinante()).Defeitos.Should().Equal(DefeitoDaAssinatura.QuantidadeDeAssinantesDiferenteDeUm);

    [Fact(DisplayName = "Contra-assinatura não é aceita")]
    public void ContraAssinatura_NaoEIntegra() =>
        Conferir(Bloco().ComContraAssinatura(_certificado)).Defeitos.Should().Equal(DefeitoDaAssinatura.ContraAssinaturaPresente);

    [Fact(DisplayName = "O carimbo de tempo, que não é assinado, é aceito e ignorado")]
    public void CarimboDeTempoNaoAssinado_EIntegra() =>
        Conferir(Bloco().ComAtributoNaoAssinado("1.2.840.113549.1.9.16.2.14", [0x30, 0x00])).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "Resumo SHA-1 não é aceito")]
    public void ResumoSha1_NaoEIntegra() =>
        Conferir(Bloco().ComResumo(BlocoCmsBuilder.Sha1)).Defeitos.Should().Equal(DefeitoDaAssinatura.ResumoNaoAceito);

    [Theory(DisplayName = "Resumo mais forte que o SHA-256 é aceito")]
    [InlineData("2.16.840.1.101.3.4.2.2")]
    [InlineData("2.16.840.1.101.3.4.2.3")]
    public void ResumoMaisForte_EIntegra(string resumo) => Conferir(Bloco().ComResumo(resumo)).EstaIntegra.Should().BeTrue();

    [Fact(DisplayName = "O resumo declarado diferente do usado desfaz a assinatura")]
    public void ResumoDeclaradoDiferenteDoUsado_NaoCorresponde()
    {
        byte[] espaco = new BlocoCmsEscritoBuilder(_certificado).ComResumoDeclarado("2.16.840.1.101.3.4.2.3").Build();

        AssinaturaDigital.Conferir(espaco, Conteudo).Defeitos.Should().Equal(DefeitoDaAssinatura.AssinaturaNaoCorresponde);
    }

    [Fact(DisplayName = "Conteúdo embutido no bloco não é aceito, mesmo igual ao conteúdo coberto")]
    public void ConteudoEmbutido_NaoEIntegra() =>
        Conferir(Bloco().ComConteudoEmbutido())
            .Defeitos.Should().Equal(DefeitoDaAssinatura.ConteudoEmbutido, DefeitoDaAssinatura.AssinaturaNaoCorresponde);

    [Fact(DisplayName = "Bloco sem o certificado de quem assinou não é aceito")]
    public void SemOCertificado_NaoEIntegra() =>
        Conferir(Bloco().SemOCertificadoDeQuemAssina())
            .Defeitos.Should().Equal(DefeitoDaAssinatura.CertificadoDeQuemAssinouAusente);

    [Theory(DisplayName = "O que não é um bloco CMS é recusado sem exceção, com o tipo dela no resultado")]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0x00, 0x00, 0x00 })]
    [InlineData(new byte[] { 0x30, 0x80, 0x01 })]
    [InlineData(new byte[] { 0x30, 0x03, 0x02, 0x01, 0x05 })]
    public void BlocoIlegivel_NaoEIntegra(byte[] espaco)
    {
        ResultadoDaAssinaturaDigital resultado = AssinaturaDigital.Conferir(espaco, Conteudo);

        resultado.Defeitos.Should().Equal(DefeitoDaAssinatura.BlocoIlegivel);
        resultado.TipoDaExcecao.Should().BeOneOf(nameof(AsnContentException), nameof(CryptographicException));
    }

    [Theory(DisplayName = "O certificado malformado dentro de um bloco bem formado torna o bloco ilegível, sem exceção")]
    [InlineData(new byte[] { 0x30, 0x00 })]
    [InlineData(new byte[] { 0x30, 0x03, 0x02, 0x01, 0x05 })]
    public void CertificadoMalformado_BlocoIlegivel(byte[] codificado)
    {
        byte[] espaco = new BlocoCmsEscritoBuilder(_certificado).ComOutroCertificado(codificado).Build();

        ResultadoDaAssinaturaDigital resultado = AssinaturaDigital.Conferir(espaco, Conteudo);

        resultado.Defeitos.Should().Equal(DefeitoDaAssinatura.BlocoIlegivel);
        resultado.TipoDaExcecao.Should().Be(nameof(CryptographicException));
    }

    [Fact(DisplayName = "Com chave fraca, todos os defeitos que não dependem dela saem juntos, na ordem das conferências")]
    public void DefeitosComChaveFraca_SaemJuntosENaOrdem()
    {
        using X509Certificate2 fraco = autoridade.CertificadoDePessoa().ComChave(static () => RSA.Create(1024)).Build();
        BlocoCmsBuilder bloco = new BlocoCmsBuilder(fraco)
            .SemDataDeclarada().ComResumo(BlocoCmsBuilder.Sha1).ComConteudoEmbutido().ComContraAssinatura(_certificado).ComSobra(0x01);

        Conferir(bloco, OutroConteudo).Defeitos.Should().Equal(
            DefeitoDaAssinatura.SobraDiferenteDeZeros,
            DefeitoDaAssinatura.ConteudoEmbutido,
            DefeitoDaAssinatura.ContraAssinaturaPresente,
            DefeitoDaAssinatura.AtributosAssinadosAusentes,
            DefeitoDaAssinatura.ResumoNaoAceito,
            DefeitoDaAssinatura.ChaveNaoAceita);
    }

    [Fact(DisplayName = "Com chave aceita, os defeitos dos atributos e da correspondência também saem juntos e na ordem")]
    public void DefeitosComChaveAceita_SaemJuntosENaOrdem()
    {
        BlocoCmsBuilder bloco = Bloco()
            .ComTipoDoConteudo(BlocoCmsEscritoBuilder.DadosAssinados).ComResumo(BlocoCmsBuilder.Sha1)
            .ComAtributo("1.2.840.113549.1.9.16.2.47", [0x30, 0x06, 0x30, 0x04, 0x30, 0x02, 0x04, 0x00]).ComSobra(0x01);

        Conferir(bloco, OutroConteudo).Defeitos.Should().Equal(
            DefeitoDaAssinatura.SobraDiferenteDeZeros,
            DefeitoDaAssinatura.TipoDoConteudoInvalido,
            DefeitoDaAssinatura.ResumoNaoAceito,
            DefeitoDaAssinatura.AtributoIdentificaOutroCertificado,
            DefeitoDaAssinatura.AssinaturaNaoCorresponde);
    }

    [Fact(DisplayName = "O texto do resultado, íntegro ou recusado, não traz nome nem CPF")]
    public void TextoDoResultado_NaoTrazDadoPessoal()
    {
        string texto = $"{Conferir(Bloco())} {Conferir(Bloco(), OutroConteudo)}";

        _certificado.Subject.Should().Contain(CertificadoBuilder.Nome).And.Contain(CertificadoBuilder.Cpf);
        texto.Should().NotContain(CertificadoBuilder.Nome).And.NotContain(CertificadoBuilder.Cpf);
    }

    private static ResultadoDaAssinaturaDigital Conferir(BlocoCmsBuilder bloco, byte[]? conteudoCoberto = null) =>
        AssinaturaDigital.Conferir(bloco.Build(), conteudoCoberto ?? Conteudo);

    private BlocoCmsBuilder Bloco() => new(_certificado);

    private ResultadoDaAssinaturaDigital ConferirComOutrosCertificados(int quantidade, params byte[] sobra)
    {
        X509Certificate2[] outros =
            [.. Enumerable.Range(0, quantidade).Select(_ => autoridade.CertificadoDePessoa().Build())];
        ResultadoDaAssinaturaDigital resultado = Conferir(Bloco().ComOutrosCertificados(outros).ComSobra(sobra));
        Array.ForEach(outros, static outro => outro.Dispose());

        return resultado;
    }
}
