namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Diagnostics.Metrics;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada.CenarioDoResultadoDaChamada;

public sealed class LeituraIsoladaDasConvocacoesTests
{
    [Fact]
    public async Task ListarConvocacoesAsync_FalhaDepoisDeUmEnvio_DescartaMensagensEPermiteNovaTentativa()
    {
        CenarioDoResultadoDaChamada cenario = new();
        IEncerramentoDoPrazoRepository repositorio = Preparar(cenario);
        bool falhar = true;
        cenario.Convocacoes.DaChamadaAsync(cenario.ChamadasDoProcesso[1].ChamadaId, Arg.Any<CancellationToken>())
            .Returns(_ => falhar ? throw new InvalidOperationException() : Task.FromResult<IReadOnlyList<ConvocacaoView>>([cenario.Convocados[1]]));
        using ServiceProvider servicos = CriarServicos(cenario, repositorio);
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, NullLogger<LeituraIsoladaDosPrazos>.Instance);
        (await leitura.ListarConvocacoesAsync(cenario.ProcessoId, cenario.Agora, 100, CancellationToken.None)).Should().BeEmpty();
        falhar = false;
        (await leitura.ListarConvocacoesAsync(cenario.ProcessoId, cenario.Agora, 100, CancellationToken.None)).Should().HaveCount(2);
    }

    [Fact]
    public async Task ListarConvocacoesAsync_CancelamentoDepoisDeUmEnvio_NaoRetornaMensagensNemRegistraFalha()
    {
        CenarioDoResultadoDaChamada cenario = new();
        IEncerramentoDoPrazoRepository repositorio = Preparar(cenario);
        using CancellationTokenSource cancelamento = new();
        CancelarNaSegundaChamada(cenario, cancelamento);
        using ServiceProvider servicos = CriarServicos(cenario, repositorio);
        using MetricasDasFalhasDeLeituraDosPrazos metricas = new();
        using MedicaoDasFalhas medicao = new(metricas);
        ILogger<LeituraIsoladaDosPrazos> logger = CriarLogger();
        LeituraIsoladaDosPrazos leitura = new(servicos.GetRequiredService<IServiceScopeFactory>(), metricas, logger);
        Func<Task> acao = () => leitura.ListarConvocacoesAsync(cenario.ProcessoId, cenario.Agora, 100, cancelamento.Token);
        await acao.Should().ThrowAsync<OperationCanceledException>();
        await repositorio.Received().ListarPreenchimentosDasConvocacoesAsync(cenario.ProcessoId, "HABILITACAO", Arg.Any<IReadOnlyCollection<Guid>>(), 100, Arg.Any<CancellationToken>());
        medicao.Falhas.Should().Be(0);
        logger.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(ILogger.Log)).Should().BeEmpty();
    }

    private static void CancelarNaSegundaChamada(CenarioDoResultadoDaChamada cenario, CancellationTokenSource cancelamento)
    {
        cenario.Convocacoes.DaChamadaAsync(cenario.ChamadasDoProcesso[1].ChamadaId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                cancelamento.Cancel();
                return Task.FromCanceled<IReadOnlyList<ConvocacaoView>>(cancelamento.Token);
            });
    }

    private static ILogger<LeituraIsoladaDosPrazos> CriarLogger()
    {
        ILogger<LeituraIsoladaDosPrazos> logger = Substitute.For<ILogger<LeituraIsoladaDosPrazos>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private sealed class MedicaoDasFalhas : IDisposable
    {
        private readonly MeterListener _medidor = new();
        public long Falhas { get; private set; }

        public MedicaoDasFalhas(MetricasDasFalhasDeLeituraDosPrazos metricas)
        {
            _medidor.InstrumentPublished = (instrumento, leitor) => { if (instrumento.Meter == metricas.Medidor) leitor.EnableMeasurementEvents(instrumento); };
            _medidor.SetMeasurementEventCallback<long>((_, valor, _, _) => Falhas += valor);
            _medidor.Start();
        }

        public void Dispose() => _medidor.Dispose();
    }

    private static IEncerramentoDoPrazoRepository Preparar(CenarioDoResultadoDaChamada cenario)
    {
        FaseCronograma fase = FaseDeHabilitacao();
        VersaoConfiguracao versao = cenario.Publicar(new(fase) { Formularios = [FormularioComFim(fase, FimDoEnvio)] });
        cenario.Convocar(cenario.Chamar(versao, 1));
        cenario.Convocar(cenario.Chamar(versao, 2));
        IEncerramentoDoPrazoRepository repositorio = Substitute.For<IEncerramentoDoPrazoRepository>();
        repositorio.TemEnvioDeConvocacaoAsync(cenario.ProcessoId, "HABILITACAO", FimDoEnvio, Arg.Any<CancellationToken>()).Returns(true);
        repositorio.ListarPreenchimentosDasConvocacoesAsync(cenario.ProcessoId, "HABILITACAO", Arg.Any<IReadOnlyCollection<Guid>>(), 100,
            Arg.Any<CancellationToken>()).Returns(_ => new[] { Guid.NewGuid() });
        return repositorio;
    }

    private static ServiceProvider CriarServicos(CenarioDoResultadoDaChamada cenario, IEncerramentoDoPrazoRepository repositorio)
    {
        ServiceCollection servicos = new();
        servicos.AddScoped(_ => new PrazosAEncerrarDasConvocacoes(new ChamadasDoProcesso(cenario.Chamadas, cenario.Processos, cenario.Codecs),
            cenario.Convocacoes, repositorio, NullLogger<PrazosAEncerrarDasConvocacoes>.Instance));
        return servicos.BuildServiceProvider();
    }
}
