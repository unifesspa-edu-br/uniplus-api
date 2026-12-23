namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas;

using System.Globalization;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

using AwesomeAssertions;

using Unifesspa.UniPlus.Verificador.Assinaturas;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

public sealed class ValidadeDosCertificadosOficiaisTests(AutoridadeCertificadoraDeTeste autoridade)
    : IClassFixture<AutoridadeCertificadoraDeTeste>
{
    private static readonly DateTimeOffset Instante = AutoridadeCertificadoraDeTeste.Instante;

    private readonly CertificadosOficiais _oficiais = new([autoridade.Raiz], [autoridade.Intermediaria]);

    [Theory(DisplayName = "A validade é conferida no instante dado, do primeiro segundo até o anterior ao do fim")]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(3599, true)]
    [InlineData(3600, false)]
    public void Validade_EConferidaNoInstante(int segundosDepoisDoInicio, bool valido)
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ValidoEntre(Instante, Instante.AddHours(1)).Build();

        _oficiais.Conferir(certificado, [], Instante.AddSeconds(segundosDepoisDoInicio))
            .Recusas.Should().Equal(valido ? [] : [RecusaDoCertificado.ForaDaValidade]);
    }

    [Fact(DisplayName = "O certificado vencido é recusado, qualquer que seja a data de assinatura declarada")]
    public void DataDeclarada_NaoContaNaValidade()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ValidoAte(Instante.AddHours(1)).Build();
        AssinaturaDigital assinatura = AssinaturaDigital
            .Conferir(new BlocoCmsBuilder(certificado).Build(), BlocoCmsBuilder.Conteudo).Assinatura!;

        _oficiais.Conferir(assinatura.CertificadoDeQuemAssinou, assinatura.DemaisCertificados, Instante.AddHours(2))
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDaValidade);
    }

    [Fact(DisplayName = "O certificado vencido e sem caminho até uma raiz aceita recebe as duas recusas")]
    public void VencidoESemCaminho_RecebeAsDuasRecusas()
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().ValidoAte(Instante.AddHours(1)).Build();

        new CertificadosOficiais([autoridade.Raiz], []).Conferir(certificado, [], Instante.AddHours(2))
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas, RecusaDoCertificado.ForaDaValidade);
    }

    [Theory(DisplayName = "O certificado com extensão ilegível também tem a validade conferida")]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(3600, true)]
    public void ExtensaoIlegivel_NaoEscondeAValidade(int segundosDepoisDoInicio, bool foraDaValidade)
    {
        DateTimeOffset instante = Instante.AddSeconds(segundosDepoisDoInicio);

        DeveRecusarPelaCadeia(DeUmaHora().ComUsoDaChaveIlegivel(), instante, foraDaValidade).TipoDaExcecao.Should().BeNull();
        DeveRecusarPelaCadeia(DeUmaHora().ComRestricoesBasicasIlegiveis(), instante, foraDaValidade).TipoDaExcecao.Should().BeNull();
    }

    [Theory(DisplayName = "O certificado cujo caminho não se consegue montar também tem a validade conferida")]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(3600, true)]
    public void CaminhoQueNaoSeMonta_NaoEscondeAValidade(int segundosDepoisDoInicio, bool foraDaValidade) =>
        DeveRecusarPelaCadeia(DeUmaHora().ComDelegacao(), Instante.AddSeconds(segundosDepoisDoInicio), foraDaValidade)
            .TipoDaExcecao.Should().Be(nameof(CryptographicException));

    [Theory(DisplayName = "O certificado com data ilegível ou impossível é recusado também pela validade, sem exceção")]
    [InlineData(0, 12, "X")]
    [InlineData(1, 12, "X")]
    [InlineData(0, 2, "13")]
    [InlineData(1, 2, "13")]
    public void DataIlegivel_ForaDaValidade(int horasDepoisDoInicio, int posicao, string escrito)
    {
        using X509Certificate2 emitido = DeUmaHora().Build();
        byte[] bytes = emitido.RawData;
        string data = Instante.AddHours(horasDepoisDoInicio).ToString("yyMMddHHmmss'Z'", CultureInfo.InvariantCulture);
        Encoding.ASCII.GetBytes(escrito).CopyTo(bytes, bytes.AsSpan().IndexOf(Encoding.ASCII.GetBytes(data)) + posicao);
        using X509Certificate2 certificado = X509CertificateLoader.LoadCertificate(bytes);

        _oficiais.Conferir(certificado, [], Instante)
            .Recusas.Should().Equal(RecusaDoCertificado.ForaDasCadeiasAceitas, RecusaDoCertificado.ForaDaValidade);
    }

    [Fact(DisplayName = "A intermediária vencida deixa o certificado fora da validade")]
    public void IntermediariaVencida_ForaDaValidade()
    {
        using X509Certificate2 vencida = autoridade.IntermediariaVencida();

        Conferir(new CertificadosOficiais([autoridade.Raiz], [vencida])).Should().Equal(RecusaDoCertificado.ForaDaValidade);
    }

    [Fact(DisplayName = "A raiz vencida não impede criar as cadeias, e deixa o certificado fora da validade")]
    public void RaizVencida_ForaDaValidade()
    {
        using X509Certificate2 vencida = autoridade.RaizVencida();

        Conferir(new CertificadosOficiais([vencida], [autoridade.Intermediaria])).Should().Equal(RecusaDoCertificado.ForaDaValidade);
    }

    [Theory(DisplayName = "Entre duas intermediárias de mesmo nome e chave, vale a que está na validade, em qualquer ordem")]
    [InlineData(true)]
    [InlineData(false)]
    public void IntermediariaRenovada_SemRecusa(bool vencidaPrimeiro)
    {
        using X509Certificate2 vencida = autoridade.IntermediariaVencida();
        X509Certificate2[] intermediarias =
            vencidaPrimeiro ? [vencida, autoridade.Intermediaria] : [autoridade.Intermediaria, vencida];

        Conferir(new CertificadosOficiais([autoridade.Raiz], intermediarias)).Should().BeEmpty();
    }

    private CertificadoBuilder DeUmaHora() => autoridade.CertificadoDePessoa().ValidoEntre(Instante, Instante.AddHours(1));

    private ResultadoDoCertificado DeveRecusarPelaCadeia(CertificadoBuilder pessoa, DateTimeOffset instante, bool foraDaValidade)
    {
        using X509Certificate2 certificado = pessoa.Build();
        RecusaDoCertificado[] daValidade = foraDaValidade ? [RecusaDoCertificado.ForaDaValidade] : [];

        ResultadoDoCertificado resultado = _oficiais.Conferir(certificado, [], instante);

        resultado.Recusas.Should().Equal([RecusaDoCertificado.ForaDasCadeiasAceitas, .. daValidade]);
        return resultado;
    }

    private IReadOnlyList<RecusaDoCertificado> Conferir(CertificadosOficiais oficiais)
    {
        using X509Certificate2 certificado = autoridade.CertificadoDePessoa().Build();

        return oficiais.Conferir(certificado, [], Instante).Recusas;
    }
}
