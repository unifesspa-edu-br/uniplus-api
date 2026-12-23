namespace Unifesspa.UniPlus.Verificador.UnitTests.Assinaturas.Pdf;

using System.Collections.ObjectModel;

using AwesomeAssertions;

using NSubstitute;

using UglyToad.PdfPig.Core;

using Unifesspa.UniPlus.Verificador.Assinaturas.Pdf;
using Unifesspa.UniPlus.Verificador.UnitTests.Cenarios;

/// <summary>As revisões aceitas, a ordem das recusas e a quantidade de assinaturas.</summary>
public sealed class MudancasDaAssinaturaTests
{
    [Theory(DisplayName = "Uma, duas e três assinaturas seguidas são aceitas, na mesma página e em páginas diferentes")]
    [InlineData(false, 1, 1, 1)]
    [InlineData(false, 1, 2, 3)]
    [InlineData(false, 2, 2, 2)]
    [InlineData(false, 3, 3, 1)]
    [InlineData(true, 6, 6, 6)]
    [InlineData(true, 1, 6, 3)]
    public void AssinaturasSeguidas_SaoAceitas(bool sobreOPdfDoSistema, params int[] paginas)
    {
        DocumentoAssinadoBuilder documento = Documento(sobreOPdfDoSistema);
        for (int quantidade = 1; quantidade <= 3; quantidade++)
        {
            documento.ComAssinatura(assinatura => assinatura.NaPagina(paginas[quantidade - 1])).DeveAceitar(quantidade);
        }

        documento.Conferir().Assinaturas.Select(static assinatura => assinatura.Pagina).Should().Equal(paginas);
    }

    [Theory(DisplayName = "AcroForm, Fields, SigFlags e Annots podem estar em objeto separado, desde a primeira assinatura ou a partir de outra")]
    [InlineData(false, "AcroForm")]
    [InlineData(false, "Fields")]
    [InlineData(false, "Annots")]
    [InlineData(false, "SigFlags")]
    [InlineData(false, "Fields", "SigFlags")]
    [InlineData(false, "AcroForm", "Fields", "Annots")]
    [InlineData(false, "AcroForm", "Fields", "SigFlags", "Annots")]
    [InlineData(true, "AcroForm", "Fields")]
    [InlineData(true, "AcroForm", "Fields", "SigFlags", "Annots")]
    public void ValoresEmObjetoSeparado_SaoAceitos(bool sobreOPdfDoSistema, params string[] chaves)
    {
        DocumentoAssinadoBuilder desdeAPrimeira = Documento(sobreOPdfDoSistema).ComAssinatura(assinatura => assinatura.Separando(chaves));
        desdeAPrimeira.ComAssinatura().DeveAceitar(2);
        desdeAPrimeira.ComAssinatura().DeveAceitar(3);

        DocumentoAssinadoBuilder desdeASegunda = Documento(sobreOPdfDoSistema).ComAssinatura();
        desdeASegunda.ComAssinatura(assinatura => assinatura.Separando(chaves)).DeveAceitar(2);
        desdeASegunda.ComAssinatura().DeveAceitar(3);
    }

    [Theory(DisplayName = "O texto padrão e as fontes podem entrar em qualquer uma das assinaturas, com ou sem a restrição na primeira")]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, false)]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, true)]
    [InlineData(false, 2, true)]
    [InlineData(true, 3, false)]
    public void FormasMedidas_SaoAceitas(bool sobreOPdfDoSistema, int assinaturaComFontes, bool comRestricao)
    {
        DocumentoAssinadoBuilder documento = Documento(sobreOPdfDoSistema);
        for (int ordem = 1; ordem <= 3; ordem++)
        {
            documento.ComAssinatura(assinatura =>
            {
                _ = ordem == assinaturaComFontes ? assinatura.ComFontes() : assinatura;
                _ = ordem == 1 && comRestricao ? assinatura.ComRestricao() : assinatura;
            });
        }

        documento.DeveAceitar(3);
    }

    [Fact(DisplayName = "De cada assinatura são entregues o nome do campo, o bloco, o trecho, a página e a área do carimbo")]
    public void DadosDaAssinatura_SaoEntregues()
    {
        DocumentoAssinadoBuilder documento = new DocumentoAssinadoBuilder().ComAssinatura();
        int fimDaPrimeira = documento.Tamanho;

        IReadOnlyList<AssinaturaNoPdf> assinaturas =
            documento.ComAssinatura(static assinatura => assinatura.NaPagina(3)).Conferir().Assinaturas;

        assinaturas.Select(static assinatura => assinatura.Pagina).Should().Equal(1, 3);
        assinaturas[0].Trecho.Fim.Should().Be(fimDaPrimeira);
        assinaturas[1].NomeDoCampo.Bytes.ToArray().Should().Equal("Assinatura 2"u8.ToArray());
        assinaturas[1].Bloco.Bytes.ToArray().Should().StartWith([0x30, 0x82, 0x00, 0x02]).And.HaveCount(32);
        assinaturas[1].Retangulo.Should().Be(new PdfRectangle(10, 20.5, 175, 65.5));
        assinaturas[1].Bloco.PosicaoEmHexadecimal.Should()
            .Be((assinaturas[1].Trecho.FimDaPrimeiraParte, assinaturas[1].Trecho.ComecoDaSegundaParte));
        assinaturas[1].Trecho.Fim.Should().Be(documento.Tamanho);
    }

    [Fact(DisplayName = "Um valor da assinatura pode estar em um objeto novo da mesma revisão, menos o tipo e o tamanho de um stream")]
    public void ValorEmObjetoNovo_EAceito() => new DocumentoAssinadoBuilder().ComAssinatura().ComAssinatura(static assinatura => assinatura
        .Trocar("/T(Assinatura 2)", "/T @nome").ComObjeto("nome", "(Assinatura 2)")
        .Trocar("/Rect[10 20.5 175 65.5]", "/Rect @area").ComObjeto("area", "[10 20.5 @direita 65.5]").ComObjeto("direita", "175")
        .Trocar("/SigFlags 3", "/SigFlags @indicador").ComObjeto("indicador", "3")).DeveAceitar(2);

    [Fact(DisplayName = "Quem recebe as assinaturas aceitas não consegue mudar a lista")]
    public void Assinaturas_NaoMudamDepoisDaConferencia() =>
        new DocumentoAssinadoBuilder().ComAssinatura().Conferir().Assinaturas.Should().BeOfType<ReadOnlyCollection<AssinaturaNoPdf>>();

    [Fact(DisplayName = "As assinaturas a mais aparecem na quantidade, e as que faltam também")]
    public void Quantidade_NaoFicaEscondida()
    {
        DocumentoAssinadoBuilder documento = new();
        documento.DeveAceitar(0);
        documento.ComAssinatura().ComAssinatura().ComAssinatura().ComAssinatura().ComTextoNoFim("resto que não é lido");

        MudancasDaAssinatura mudancas = documento.Conferir(assinaturasEsperadas: 2);

        mudancas.Recusa.Should().BeNull();
        mudancas.Assinaturas.Should().HaveCount(3);
    }

    [Fact(DisplayName = "Vale o motivo da primeira revisão com problema, ainda que a leitura tenha parado em outra depois dela")]
    public void PrimeiraRevisaoComProblema_DaOMotivo()
    {
        static void ComOutroIdioma(AssinaturaEscrita assinatura) => assinatura.Trocar("/Lang(pt-BR)", "/Lang(en)");

        new DocumentoAssinadoBuilder().ComAssinatura(ComOutroIdioma).ComTextoNoFim("texto").DeveRecusarPelaAlteracao(1);
        new DocumentoAssinadoBuilder().ComAssinatura().ComAssinatura(ComOutroIdioma).ComTextoNoFim("texto").DeveRecusarPelaAlteracao(2);
        new DocumentoAssinadoBuilder().ComAssinatura().ComTextoNoFim("texto").DeveRecusarPelaForma(2);
        new DocumentoAssinadoBuilder().ComAssinatura()
            .ComAssinatura(static assinatura => assinatura.NaRevisao(static revisao => revisao.ComValor("Root", "3 0 R")))
            .DeveRecusarPelaAlteracao(2);
    }

    [Fact(DisplayName = "A falha inesperada vira recusa, só com o tipo dela")]
    public void FalhaInesperada_ViraRecusa() =>
        ConferirComFalha(new NotSupportedException("trecho do arquivo"))
            .DeveRecusar(RecusaDaRevisao.FormatoNaoReconhecido, 1, nameof(NotSupportedException));

    [Fact(DisplayName = "O pedido de cancelamento e a falta de memória não viram recusa")]
    public void CancelamentoEFaltaDeMemoria_Sobem()
    {
        FluentActions.Invoking(static () => ConferirComFalha(new OperationCanceledException())).Should().Throw<OperationCanceledException>();
        FluentActions.Invoking(static () => ConferirComFalha(new InsufficientMemoryException())).Should().Throw<OutOfMemoryException>();
    }

    private static MudancasDaAssinatura ConferirComFalha(Exception falha)
    {
        IReadOnlyList<ObjetoDoPdf> objetos = Substitute.For<IReadOnlyList<ObjetoDoPdf>>();
        objetos.GetEnumerator().Returns(_ => throw falha);
        ResultadoDaLeituraDasRevisoes leitura = ResultadoDaLeituraDasRevisoes.Lidas([new RevisaoDoPdf(objetos, [], 0, 0, 0, 0)]);

        return MudancasDaAssinatura.Conferir(DocumentoGerado.Ler(new PdfGeradoBuilder().Build()), leitura, 0);
    }

    private static DocumentoAssinadoBuilder Documento(bool sobreOPdfDoSistema) =>
        sobreOPdfDoSistema ? DocumentoAssinadoBuilder.SobreOPdfDoSistema() : new DocumentoAssinadoBuilder();
}
