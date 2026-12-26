namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.GeradorDePdf;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.GeradorDePdf;

public sealed class RepeticaoETempoDoGeradorDePdfTests
{
    private static readonly TimeSpan TempoPorTentativa = new GeradorDePdfOptions().TempoPorTentativa;
    private static readonly TimeSpan TempoTotal = new GeradorDePdfOptions().TempoTotal;

    [Fact]
    public async Task GerarAsync_Codigo503Passageiro_RepeteOMesmoPedidoEDevolveOPdf()
    {
        using RedeSimulada rede = new((ordem, _) => Task.FromResult(RedeSimulada.Resposta(
            ordem < 3 ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK, new ByteArrayContent(RedeSimulada.Pdf))));
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        byte[] pdf = await Gerar(ambiente);

        pdf.Should().Equal(RedeSimulada.Pdf);
        rede.Chamadas.Should().Be(3);
        rede.Formularios.Should().AllSatisfy(formulario => formulario.Should().Equal(rede.Formularios[0]));
    }

    [Fact]
    public async Task GerarAsync_Codigo503Persistente_DesisteDepoisDasRepeticoesConfiguradas()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.ServiceUnavailable, []);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede, (nameof(GeradorDePdfOptions.MaximoDeRepeticoes), "1"));

        await DeveFalharAsync(Gerar(ambiente), MotivoDaFalhaNaGeracaoDoPdf.Indisponivel);

        rede.Chamadas.Should().Be(2);
        ambiente.Logs.Tudo.Should().Contain("Motivo=Indisponivel CodigoHttp=503");
    }

    [Fact]
    public async Task GerarAsync_FalhaDeConexao_RepeteEDepoisFalhaComoIndisponivel()
    {
        using RedeSimulada rede = new((_, _) => throw new HttpRequestException(HttpRequestError.ConnectionError));
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        await DeveFalharAsync(Gerar(ambiente), MotivoDaFalhaNaGeracaoDoPdf.Indisponivel);

        rede.Chamadas.Should().Be(3);
    }

    [Fact]
    public async Task GerarAsync_ConexaoCaiDuranteALeitura_FalhaComoIndisponivel()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(CorpoSemTamanho.QueCai());
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        await DeveFalharAsync(Gerar(ambiente), MotivoDaFalhaNaGeracaoDoPdf.Indisponivel);
    }

    [Fact]
    public async Task GerarAsync_TentativaPassaDoTempo_FalhaSemRepetir()
    {
        using RedeSimulada rede = RedeSimulada.QueNuncaResponde();
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        Task<byte[]> geracao = Gerar(ambiente);
        await rede.PrimeiraChamada;
        ambiente.Relogio.Advance(TempoPorTentativa);

        await DeveFalharAsync(geracao, MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado);
        rede.Chamadas.Should().Be(1);
    }

    [Fact]
    public async Task GerarAsync_LeituraDoPdfPassaDoTempoTotal_FalhaComoTempoEsgotado()
    {
        CorpoSemTamanho corpo = CorpoSemTamanho.QuePara();
        using RedeSimulada rede = RedeSimulada.QueResponde(corpo);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        Task<byte[]> geracao = Gerar(ambiente);
        await corpo.LeituraIniciada;
        ambiente.Relogio.Advance(TempoTotal);

        await DeveFalharAsync(geracao, MotivoDaFalhaNaGeracaoDoPdf.TempoEsgotado);
    }

    [Fact]
    public async Task GerarAsync_CanceladoDuranteOEnvio_PropagaOCancelamento()
    {
        using CancellationTokenSource cancelamento = new();
        using RedeSimulada rede = RedeSimulada.QueNuncaResponde();
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        Task<byte[]> geracao = Gerar(ambiente, cancelamento.Token);
        await rede.PrimeiraChamada;
        await cancelamento.CancelAsync();

        await FluentActions.Awaiting(() => geracao).Should().ThrowAsync<OperationCanceledException>();
        rede.Chamadas.Should().Be(1);
    }

    [Fact]
    public async Task GerarAsync_CanceladoAntesDoEnvio_NaoChamaOServico()
    {
        using RedeSimulada rede = RedeSimulada.QueResponde(HttpStatusCode.OK, RedeSimulada.Pdf);
        using AmbienteDoGerador ambiente = AmbienteDoGerador.ComRede(rede);

        await FluentActions.Awaiting(() => Gerar(ambiente, new CancellationToken(canceled: true)))
            .Should().ThrowAsync<OperationCanceledException>();

        rede.Chamadas.Should().Be(0);
    }

    private static Task<byte[]> Gerar(AmbienteDoGerador ambiente, CancellationToken cancellationToken = default) =>
        ambiente.Gerador.GerarAsync(DocumentosDeTeste.Resultado(), cancellationToken);

    private static async Task DeveFalharAsync(Task<byte[]> geracao, MotivoDaFalhaNaGeracaoDoPdf motivo) =>
        (await FluentActions.Awaiting(() => geracao).Should().ThrowAsync<FalhaNaGeracaoDoPdfException>())
            .Which.Motivo.Should().Be(motivo);
}
