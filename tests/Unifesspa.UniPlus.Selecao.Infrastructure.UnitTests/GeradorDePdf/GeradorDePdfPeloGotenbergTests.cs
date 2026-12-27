namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Globalization;
using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class GeradorDePdfPeloGotenbergTests
{
    private static readonly ParteRecebida[] CamposEsperados =
    [
        new("paperSize", null, "A4"),
        new("marginTop", null, "1.5cm"),
        new("marginLeft", null, "1.5cm"),
        new("marginRight", null, "1.5cm"),
        new("nativeTaggedPdf", null, "true"),
        new("stages", null, """[{"op":"optimize"},{"op":"remediate","profile":["PDF/A-2b","PDF/UA-1"],"language":"pt-BR"}]"""),
        new("marginBottom", null, "2.86cm"),
    ];

    [Fact]
    public async Task GerarAsync_RespostaComPdf_DevolveOsBytesRecebidos()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        byte[] pdf = await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);

        pdf.Should().Equal(RedeSimulada.Pdf);
        rede.Enderecos.Should().Equal(new Uri($"{AmbienteDoGerador.Endereco}/forms/chromium/convert/html"));
    }

    [Fact]
    public async Task GerarAsync_Pedido_LevaAPaginaORodapeEOsCamposDaConversao()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);
        DocumentoComTabelas documento = DocumentosDeTeste.Resultado();

        await ambiente.Gerador.GerarAsync(documento, CancellationToken.None);

        rede.Formularios.Single().Should().Equal(
        [
            new ParteRecebida("files", "index.html", PaginaHtmlDoDocumento.Montar(documento)),
            new ParteRecebida("files", "footer.html", PaginaHtmlDoDocumento.Rodape(documento.Assinantes)),
            .. CamposEsperados,
        ]);
    }

    [Theory(DisplayName = "Só o documento deitado pede ao serviço a página deitada")]
    [InlineData(OrientacaoDaPagina.EmPe, new string[0])]
    [InlineData(OrientacaoDaPagina.Deitada, new[] { "true" })]
    public async Task GerarAsync_Orientacao_VaiNoCampoDaPaginaDeitada(OrientacaoDaPagina orientacao, string[] esperado)
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(orientacao), CancellationToken.None);

        rede.Formularios.Single().Where(static parte => parte.Nome == "landscape").Select(static parte => parte.Conteudo).Should().Equal(esperado);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("%PDF")]
    [InlineData("")]
    public async Task GerarAsync_Codigo200SemPdf_RecusaAResposta(string corpo)
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, System.Text.Encoding.UTF8.GetBytes(corpo));

        (await FalhaAsync(rede)).Should().Be(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida);
    }

    [Theory]
    [InlineData(HttpStatusCode.NoContent, MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida)]
    [InlineData(HttpStatusCode.Redirect, MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida)]
    [InlineData(HttpStatusCode.BadRequest, MotivoDaFalhaNaGeracaoDoPdf.PedidoRecusado)]
    [InlineData(HttpStatusCode.NotFound, MotivoDaFalhaNaGeracaoDoPdf.PedidoRecusado)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais)]
    [InlineData(HttpStatusCode.TooManyRequests, MotivoDaFalhaNaGeracaoDoPdf.Indisponivel)]
    [InlineData(HttpStatusCode.InternalServerError, MotivoDaFalhaNaGeracaoDoPdf.Indisponivel)]
    public async Task GerarAsync_CodigoDiferenteDe200E503_FalhaSemRepetir(HttpStatusCode codigo, MotivoDaFalhaNaGeracaoDoPdf motivo)
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(codigo, RedeSimulada.Pdf);

        (await FalhaAsync(rede)).Should().Be(motivo);
        rede.Chamadas.Should().Be(1);
    }

    [Fact]
    public async Task GerarAsync_PdfDoTamanhoMaximo_EhAceito()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede, TamanhoMaximoDoPdf(RedeSimulada.Pdf.Length));

        (await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None)).Should().Equal(RedeSimulada.Pdf);
    }

    [Fact]
    public async Task GerarAsync_PdfAcimaDoTamanhoMaximo_RecusaAResposta()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);

        (await FalhaAsync(rede, TamanhoMaximoDoPdf(RedeSimulada.Pdf.Length - 1)))
            .Should().Be(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida);
    }

    [Fact]
    public async Task GerarAsync_RespostaSemFim_ParaDeLerNoTamanhoMaximo()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(CorpoSemTamanho.QueNuncaTermina());

        (await FalhaAsync(rede, TamanhoMaximoDoPdf(1000))).Should().Be(MotivoDaFalhaNaGeracaoDoPdf.RespostaInvalida);
    }

    [Fact]
    public async Task GerarAsync_PedidoAcimaDoTamanhoMaximo_NaoEhEnviado()
    {
        long tamanho = await TamanhoDoPedidoAsync();
        using RedeSimulada noLimite = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using RedeSimulada acimaDoLimite = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(noLimite, TamanhoMaximoDoPedido(tamanho));

        await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);
        MotivoDaFalhaNaGeracaoDoPdf motivo = await FalhaAsync(acimaDoLimite, TamanhoMaximoDoPedido(tamanho - 1));

        noLimite.Chamadas.Should().Be(1);
        motivo.Should().Be(MotivoDaFalhaNaGeracaoDoPdf.DocumentoGrandeDemais);
        acimaDoLimite.Chamadas.Should().Be(0);
    }

    [Fact]
    public async Task GerarAsync_PdfGerado_RegistraTamanhosEDuracaoSemConteudo()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);

        ambiente.Logs.Tudo.Should()
            .Contain($"PDF gerado. TamanhoDoPedido={rede.Tamanhos.Single()} TamanhoDoPdf={RedeSimulada.Pdf.Length} DuracaoEmMs=0");
        NaoMostraConteudo(ambiente.Logs.Tudo);
    }

    [Fact]
    public async Task GerarAsync_ServicoRepeteOPedidoNoErro_NemOLogNemAFalhaMostramOConteudo()
    {
        byte[] corpo = System.Text.Encoding.UTF8.GetBytes(PaginaHtmlDoDocumento.Montar(DocumentosDeTeste.Resultado()));
        using HttpResponseMessage resposta = RedeSimulada.Resposta(HttpStatusCode.BadRequest, new ByteArrayContent(corpo));
        resposta.Headers.Add("X-Detalhe-Da-Recusa", PersonasDeTeste.NomeKevinCarvalho);
        using RedeSimulada rede = new((_, _) => Task.FromResult(resposta));
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        Exception falha = await FalhaDaGeracaoAsync(ambiente);

        ambiente.Logs.Tudo.Should().Contain($"Motivo=PedidoRecusado CodigoHttp=400 TamanhoDoPedido={rede.Tamanhos.Single()} DuracaoEmMs=0")
            .And.Contain("X-Detalhe-Da-Recusa: *");
        NaoMostraConteudo(ambiente.Logs.Tudo);
        NaoMostraConteudo(falha.ToString());
    }

    [Fact]
    public async Task GerarAsync_PdfDescumpreRegraDeAcessibilidade_FalhaSemRepetirNemRegistrarOValor()
    {
        const string RegrasDescumpridas = "731946";
        using HttpResponseMessage resposta = RespostaComPdf(RegrasDescumpridas);
        using RedeSimulada rede = new((_, _) => Task.FromResult(resposta));
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        FalhaNaGeracaoDoPdfException falha = await FalhaDaGeracaoAsync(ambiente);

        falha.Motivo.Should().Be(MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida);
        rede.Chamadas.Should().Be(1);
        ambiente.Logs.Tudo.Should().Contain($"Motivo=AcessibilidadeDescumprida CodigoHttp=200 TamanhoDoPedido={rede.Tamanhos.Single()} DuracaoEmMs=0")
            .And.NotContain(RegrasDescumpridas).And.NotContain("PDF gerado.");
        NaoMostraConteudo(ambiente.Logs.Tudo);
        falha.ToString().Should().NotContain(RegrasDescumpridas);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task GerarAsync_SemConfirmacaoDeAcessibilidade_Falha(string? cabecalho)
    {
        using HttpResponseMessage resposta = RespostaComPdf(cabecalho is null ? [] : [cabecalho]);
        using RedeSimulada rede = new((_, _) => Task.FromResult(resposta));

        (await FalhaAsync(rede)).Should().Be(MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida);
        rede.Chamadas.Should().Be(1);
    }

    [Fact]
    public async Task GerarAsync_VariosValoresDeAcessibilidadeComUmDiferenteDeZero_Falha()
    {
        using HttpResponseMessage resposta = RespostaComPdf("0", "2");
        using RedeSimulada rede = new((_, _) => Task.FromResult(resposta));

        (await FalhaAsync(rede)).Should().Be(MotivoDaFalhaNaGeracaoDoPdf.AcessibilidadeDescumprida);
    }

    [Fact]
    public async Task GerarAsync_NenhumaRegraDeAcessibilidadeDescumprida_DevolveOPdf()
    {
        using HttpResponseMessage resposta = RespostaComPdf("0");
        using RedeSimulada rede = new((_, _) => Task.FromResult(resposta));
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        byte[] pdf = await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);

        pdf.Should().Equal(RedeSimulada.Pdf);
    }

    // Monta a resposta sem a confirmação padrão da rede simulada: o cabeçalho leva só os valores pedidos.
    private static HttpResponseMessage RespostaComPdf(params string[] regrasDescumpridas)
    {
        HttpResponseMessage resposta = new(HttpStatusCode.OK) { Content = new ByteArrayContent(RedeSimulada.Pdf) };
        if (regrasDescumpridas.Length > 0)
        {
            resposta.Headers.Add(RedeSimulada.CabecalhoDeRegrasDescumpridas, regrasDescumpridas);
        }

        return resposta;
    }

    private static void NaoMostraConteudo(string texto) => texto.Should().NotContainAny(
        DocumentosDeTeste.Titulo,
        DocumentosDeTeste.Secao,
        DocumentosDeTeste.Legenda,
        DocumentosDeTeste.Motivo,
        PersonasDeTeste.NomeSocialFernandaDrumond,
        PersonasDeTeste.NomeKevinCarvalho);

    private static async Task<long> TamanhoDoPedidoAsync()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);
        await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);

        return rede.Tamanhos.Single()!.Value;
    }

    private static async Task<MotivoDaFalhaNaGeracaoDoPdf> FalhaAsync(RedeSimulada rede, params (string, string?)[] configuracao)
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede, configuracao);

        return (await FalhaDaGeracaoAsync(ambiente)).Motivo;
    }

    private static async Task<FalhaNaGeracaoDoPdfException> FalhaDaGeracaoAsync(AmbienteDoGerador ambiente) =>
        (await FluentActions
            .Awaiting(() => ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None))
            .Should().ThrowAsync<FalhaNaGeracaoDoPdfException>()).Which;

    private static (string, string?) TamanhoMaximoDoPdf(long bytes) =>
        (nameof(GeradorDePdfOptions.TamanhoMaximoDoPdfEmBytes), bytes.ToString(CultureInfo.InvariantCulture));

    private static (string, string?) TamanhoMaximoDoPedido(long bytes) =>
        (nameof(GeradorDePdfOptions.TamanhoMaximoDoPedidoEmBytes), bytes.ToString(CultureInfo.InvariantCulture));
}
