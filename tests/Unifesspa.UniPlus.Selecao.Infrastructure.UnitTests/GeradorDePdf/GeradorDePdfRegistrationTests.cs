namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

public sealed class GeradorDePdfRegistrationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddGeradorDePdf_SemEndereco_SobeEFalhaSoAoGerar(string? endereco)
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao((nameof(GeradorDePdfOptions.Endereco), endereco));

        Subir(ambiente).Should().NotThrow();
        (await FluentActions
            .Awaiting(() => ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None))
            .Should().ThrowAsync<FalhaNaGeracaoDoPdfException>())
            .Which.Motivo.Should().Be(MotivoDaFalhaNaGeracaoDoPdf.NaoConfigurado);
    }

    [Fact]
    public void AddGeradorDePdf_SemNenhumaConfiguracao_Sobe()
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao();

        Subir(ambiente).Should().NotThrow();
    }

    [Theory]
    [InlineData("http://gerador-pdf:3000")]
    [InlineData("https://gerador-pdf.exemplo.test/")]
    public void AddGeradorDePdf_EnderecoValido_Sobe(string endereco)
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao((nameof(GeradorDePdfOptions.Endereco), endereco));

        Subir(ambiente).Should().NotThrow();
        ambiente.Gerador.Should().NotBeNull();
    }

    [Theory]
    [InlineData(nameof(GeradorDePdfOptions.Endereco), "gerador-pdf")]
    [InlineData(nameof(GeradorDePdfOptions.Endereco), "gerador-pdf:3000")]
    [InlineData(nameof(GeradorDePdfOptions.Endereco), "/forms")]
    [InlineData(nameof(GeradorDePdfOptions.Endereco), "ftp://gerador-pdf")]
    [InlineData(nameof(GeradorDePdfOptions.TempoPorTentativa), "00:00:00")]
    [InlineData(nameof(GeradorDePdfOptions.TempoPorTentativa), "00:03:01")]
    [InlineData(nameof(GeradorDePdfOptions.TempoTotal), "00:02:59")]
    [InlineData(nameof(GeradorDePdfOptions.TempoTotal), "00:10:01")]
    [InlineData(nameof(GeradorDePdfOptions.MaximoDeRepeticoes), "0")]
    [InlineData(nameof(GeradorDePdfOptions.MaximoDeRepeticoes), "4")]
    [InlineData(nameof(GeradorDePdfOptions.EsperaAntesDeRepetir), "-00:00:01")]
    [InlineData(nameof(GeradorDePdfOptions.EsperaAntesDeRepetir), "00:00:31")]
    [InlineData(nameof(GeradorDePdfOptions.TamanhoMaximoDoPedidoEmBytes), "0")]
    [InlineData(nameof(GeradorDePdfOptions.TamanhoMaximoDoPedidoEmBytes), "16000001")]
    [InlineData(nameof(GeradorDePdfOptions.TamanhoMaximoDoPdfEmBytes), "0")]
    [InlineData(nameof(GeradorDePdfOptions.TamanhoMaximoDoPdfEmBytes), "20971521")]
    public void AddGeradorDePdf_ValorForaDoPermitido_ImpedeASubidaDizendoAChave(string chave, string valor)
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao((chave, valor));

        Subir(ambiente).Should().Throw<OptionsValidationException>()
            .Which.Failures.Should().ContainSingle().Which.Should().Contain($"GeradorDePdf:{chave}");
    }

    [Fact]
    public void AddGeradorDePdf_VariosValoresForaDoPermitido_AcusaTodosDeUmaVez()
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao(
            (nameof(GeradorDePdfOptions.Endereco), "gerador-pdf"),
            (nameof(GeradorDePdfOptions.TempoTotal), "01:00:00"),
            (nameof(GeradorDePdfOptions.MaximoDeRepeticoes), "9"),
            (nameof(GeradorDePdfOptions.TamanhoMaximoDoPdfEmBytes), "0"));

        Subir(ambiente).Should().Throw<OptionsValidationException>().Which.Failures.Should().SatisfyRespectively(
            falha => falha.Should().StartWith("GeradorDePdf:Endereco"),
            falha => falha.Should().StartWith("GeradorDePdf:TempoPorTentativa"),
            falha => falha.Should().StartWith("GeradorDePdf:MaximoDeRepeticoes"),
            falha => falha.Should().StartWith("GeradorDePdf:TamanhoMaximoDoPedidoEmBytes"));
    }

    [Fact(DisplayName = "Sem configuração, o PDF gerado tem folga até o limite de um documento a publicar")]
    public void Opcoes_SemConfiguracao_DeixamFolgaNoPdfGerado() => new GeradorDePdfOptions().TamanhoMaximoDoPdfEmBytes
        .Should().Be(GeradorDePdfOptions.TamanhoPadraoDoPdfEmBytes).And.BeLessThan(DocumentoAPublicar.TamanhoMaximoBytes);

    [Theory]
    [InlineData("https://gerador.exemplo.test/pdf")]
    [InlineData("https://gerador.exemplo.test/pdf/")]
    public async Task AddGeradorDePdf_EnderecoComCaminho_MantemOCaminhoNaConversao(string endereco)
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede, (nameof(GeradorDePdfOptions.Endereco), endereco));

        await ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), CancellationToken.None);

        rede.Enderecos.Should().Equal(new Uri("https://gerador.exemplo.test/pdf/forms/chromium/convert/html"));
    }

    [Fact]
    public void AddGeradorDePdf_Conexao_NaoSegueRedirecionamento()
    {
        using AmbienteDoGerador ambiente = AmbienteDoGerador.SoComConfiguracao();

        ConexaoDe(ambiente).AllowAutoRedirect.Should().BeFalse();
    }

    private static Action Subir(AmbienteDoGerador ambiente) =>
        () => ambiente.Servicos.GetRequiredService<IStartupValidator>().Validate();

    private static HttpClientHandler ConexaoDe(AmbienteDoGerador ambiente)
    {
        HttpMessageHandler? manipulador = ambiente.Servicos
            .GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(nameof(IGeradorDePdf));

        while (manipulador is DelegatingHandler intermediario)
        {
            manipulador = intermediario.InnerHandler;
        }

        return manipulador.Should().BeOfType<HttpClientHandler>().Subject;
    }
}
