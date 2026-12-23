namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.ApiAcademica;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

/// <summary>A repetição, os tempos máximos, a interrupção temporária e o cancelamento por quem chamou.</summary>
public sealed class LimitesDaConsultaTests
{
    private const int ChamadasQueInterrompem = 10;

    private static readonly TimeSpan EsperaAntesDeRepetir = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan TempoPorTentativa = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TempoTotal = TimeSpan.FromSeconds(12);
    private static readonly TimeSpan DuracaoDaInterrupcao = TimeSpan.FromSeconds(15);

    private static readonly VinculosNaoObtidos TempoEsgotado = new(MotivoDaConsultaNaoObtida.TempoEsgotado);
    private static readonly VinculosNaoObtidos Indisponivel = new(MotivoDaConsultaNaoObtida.Indisponivel);

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Consultar_FalhaPassageira_RepeteUmaVezEObtem(HttpStatusCode status)
    {
        using HttpResponseMessage falha = new(status);
        using HttpResponseMessage obtida = CenarioDaApiAcademica.NinguemComVinculo();
        Queue<HttpResponseMessage> respostas = new([falha, obtida]);
        using CenarioDaApiAcademica cenario = new(_ => respostas.Dequeue());

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.Relogio.ConcluirEsperaAsync(EsperaAntesDeRepetir);

        (await consulta).Should().BeOfType<VinculosObtidos>();
        cenario.Consultas.Should().HaveCount(2);
        cenario.Consultas[1].Corpo.Should().Be(cenario.Consultas[0].Corpo);
    }

    [Fact]
    public async Task Consultar_RedeForaDoAr_IndisponivelDepoisDeUmaSoRepeticao()
    {
        using CenarioDaApiAcademica cenario = new((_, _) => Task.FromException<HttpResponseMessage>(new HttpRequestException("sem rota")));

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.Relogio.ConcluirEsperaAsync(EsperaAntesDeRepetir);

        (await consulta).Should().Be(Indisponivel);
        cenario.Consultas.Should().HaveCount(2);
    }

    [Fact]
    public async Task Consultar_RespostaPedeEsperaMaior_RepeteNoPrazoDaConsulta()
    {
        using CenarioDaApiAcademica cenario = new(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
        {
            Headers = { RetryAfter = new(TimeSpan.FromHours(1)) },
        });

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.Relogio.ConcluirEsperaAsync(EsperaAntesDeRepetir);

        (await consulta).Should().Be(Indisponivel);
    }

    [Fact]
    public async Task Consultar_SemRespostaEm5Segundos_TempoEsgotadoSemRepetir()
    {
        using CenarioDaApiAcademica cenario = new(EsperarOCancelamento);

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.AguardarConsultaAsync();
        cenario.Relogio.Advance(TempoPorTentativa - TimeSpan.FromMilliseconds(1));
        consulta.IsCompleted.Should().BeFalse();
        cenario.Relogio.Advance(TimeSpan.FromMilliseconds(1));

        (await consulta).Should().Be(TempoEsgotado);
        cenario.Consultas.Should().ContainSingle();
    }

    [Fact]
    public async Task Consultar_SegundaTentativaPassaDoTempoTotal_TempoEsgotado()
    {
        using HttpResponseMessage falha = new(HttpStatusCode.ServiceUnavailable);
        TaskCompletionSource<HttpResponseMessage> primeira = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int recebidas = 0;
        using CenarioDaApiAcademica cenario = new(
            (recebida, cancelamento) => ++recebidas == 1 ? primeira.Task : EsperarOCancelamento(recebida, cancelamento),
            Opcoes("TimeoutPorTentativaEmSegundos", "8"));

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await cenario.AguardarConsultaAsync();
        cenario.Relogio.Advance(TimeSpan.FromSeconds(7));
        primeira.SetResult(falha);
        await cenario.Relogio.ConcluirEsperaAsync(EsperaAntesDeRepetir);
        await cenario.AguardarConsultaAsync();
        cenario.Relogio.Advance(TempoTotal - TimeSpan.FromSeconds(7) - EsperaAntesDeRepetir);

        (await consulta).Should().Be(TempoEsgotado);
    }

    [Fact]
    public async Task Consultar_CorpoDaRespostaNaoTermina_TempoEsgotadoNoTempoTotal()
    {
        TaskCompletionSource leituraIniciada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        CorpoObservado corpo = new(cancelamento =>
        {
            leituraIniciada.SetResult();
            return Task.Delay(Timeout.InfiniteTimeSpan, cancelamento);
        });
        using CenarioDaApiAcademica cenario = new(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = corpo });

        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync();
        await leituraIniciada.Task.WaitAsync(CenarioDaApiAcademica.LimiteDoTeste);
        cenario.Relogio.Advance(TempoTotal);

        (await consulta).Should().Be(TempoEsgotado);
    }

    [Fact]
    public async Task Consultar_CanceladaPorQuemChamou_PropagaOCancelamento()
    {
        using CenarioDaApiAcademica cenario = new(EsperarOCancelamento);
        using CancellationTokenSource cancelamento = new();
        Task<ResultadoDaConsultaDoVinculo> consulta = cenario.ConsultarUmaPessoaAsync(cancelamento.Token);
        await cenario.AguardarConsultaAsync();

        await cancelamento.CancelAsync();

        Func<Task> aguardar = () => consulta;
        await aguardar.Should().ThrowAsync<OperationCanceledException>();
        cenario.Consultas.Should().ContainSingle();
    }

    [Fact]
    public async Task Interrupcao_DezTemposEsgotados_RespondeNaHoraEVoltaATentarDepoisDe15Segundos()
    {
        bool respondendo = false;
        using CenarioDaApiAcademica cenario = new((recebida, cancelamento) => respondendo
            ? Task.FromResult(CenarioDaApiAcademica.NinguemComVinculo())
            : EsperarOCancelamento(recebida, cancelamento));
        await EsgotarOTempoDeAsync(cenario, ChamadasQueInterrompem);
        respondendo = true;

        (await cenario.ConsultarUmaPessoaAsync()).Should().Be(Indisponivel);
        cenario.Consultas.Should().HaveCount(ChamadasQueInterrompem, "durante a interrupção nada é enviado");

        cenario.Relogio.Advance(DuracaoDaInterrupcao);
        (await cenario.ConsultarUmaPessoaAsync()).Should().BeOfType<VinculosObtidos>();
    }

    [Fact]
    public async Task Interrupcao_NoveTemposEsgotados_ContinuaConsultando()
    {
        bool respondendo = false;
        using CenarioDaApiAcademica cenario = new((recebida, cancelamento) => respondendo
            ? Task.FromResult(CenarioDaApiAcademica.NinguemComVinculo())
            : EsperarOCancelamento(recebida, cancelamento));
        await EsgotarOTempoDeAsync(cenario, ChamadasQueInterrompem - 1);
        respondendo = true;

        (await cenario.ConsultarUmaPessoaAsync()).Should().BeOfType<VinculosObtidos>();
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task Interrupcao_AcessoRecusado_NaoConta(HttpStatusCode status)
    {
        using CenarioDaApiAcademica cenario = new(_ => new HttpResponseMessage(status));

        for (int consulta = 0; consulta <= ChamadasQueInterrompem; consulta++)
        {
            (await cenario.ConsultarUmaPessoaAsync()).Should().Be(new VinculosNaoObtidos(MotivoDaConsultaNaoObtida.AcessoRecusado));
        }
    }

    private static async Task EsgotarOTempoDeAsync(CenarioDaApiAcademica cenario, int quantidade)
    {
        Task<ResultadoDaConsultaDoVinculo>[] consultas = [.. Enumerable.Range(0, quantidade).Select(_ => cenario.ConsultarUmaPessoaAsync())];
        for (int recebida = 0; recebida < quantidade; recebida++)
        {
            await cenario.AguardarConsultaAsync();
        }

        cenario.Relogio.Advance(TempoPorTentativa);
        (await Task.WhenAll(consultas)).Should().OnlyContain(resultado => resultado == TempoEsgotado);
    }

    private static async Task<HttpResponseMessage> EsperarOCancelamento(
        TokensDeServico.RequisicaoRecebida recebida, CancellationToken cancelamento)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancelamento);
        throw new InvalidOperationException($"A espera de {recebida.Endereco} só termina com o cancelamento.");
    }

    private static Dictionary<string, string?> Opcoes(string opcao, string valor) =>
        new(CenarioDaApiAcademica.OpcoesValidas()) { [$"ApiAcademica:{opcao}"] = valor };
}
