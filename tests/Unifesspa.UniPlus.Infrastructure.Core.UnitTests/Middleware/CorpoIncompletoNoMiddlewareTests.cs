namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.CorpoDaRequisicao;

/// <summary>Quando o corpo chega incompleto e o pedido declara o tamanho, o tratamento espera o sinal do
/// pedido por até o limite. O sinal encerra a espera com cancelamento pelo cliente; o tempo esgotado, o
/// desligamento e a ausência de tamanho declarado seguem como erro. Corpo acima do limite não espera.</summary>
public sealed class CorpoIncompletoNoMiddlewareTests
{
    [Fact(DisplayName = "O sinal do pedido que chega durante a espera encerra a espera e o pedido sai como cancelamento pelo cliente")]
    public async Task InvokeAsync_SinalDoPedidoDuranteAEspera_Responde499ComoCancelamento()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource sinal = new();
        DefaultHttpContext contexto = CriarContexto(1000, sinal.Token);
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro = new();
        GlobalExceptionMiddleware middleware = CriarMiddleware(CorpoIncompleto(), registro, ApoioDeRequestLogging.CriarClassificador(tempo));

        Task execucao = middleware.InvokeAsync(contexto);
        sinal.Cancel();
        await execucao;

        ConferirCancelamentoPeloCliente(contexto, registro);
    }

    [Fact(DisplayName = "Sem o sinal do pedido até o limite da espera, o corpo incompleto segue como erro interno")]
    public async Task InvokeAsync_SinalNaoChegaAteOLimiteDaEspera_SegueComoErroInterno()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource sinal = new();
        DefaultHttpContext contexto = CriarContexto(1000, sinal.Token);
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro = new();
        GlobalExceptionMiddleware middleware = CriarMiddleware(CorpoIncompleto(), registro, ApoioDeRequestLogging.CriarClassificador(tempo));

        Task execucao = middleware.InvokeAsync(contexto);
        tempo.Advance(CancelamentoPeloCliente.LimiteDaEsperaPeloSinal);
        await execucao;

        ConferirErroInterno(contexto, registro);
        await ConferirCodigoNoCorpoAsync(contexto, "uniplus.internal.unexpected");
    }

    [Fact(DisplayName = "Sem tamanho declarado o corpo incompleto não espera o sinal e segue como erro interno")]
    public async Task InvokeAsync_SemTamanhoDeclarado_NaoEsperaESegueComoErroInterno()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource sinal = new();
        DefaultHttpContext contexto = CriarContexto(null, sinal.Token);
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro = new();
        GlobalExceptionMiddleware middleware = CriarMiddleware(CorpoIncompleto(), registro, ApoioDeRequestLogging.CriarClassificador(tempo));

        await middleware.InvokeAsync(contexto);

        ConferirErroInterno(contexto, registro);
        await ConferirCodigoNoCorpoAsync(contexto, "uniplus.internal.unexpected");
    }

    [Fact(DisplayName = "Corpo acima do limite com tamanho declarado não espera o sinal e responde 413")]
    public async Task InvokeAsync_CorpoAcimaDoLimite_NaoEsperaEResponde413()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource sinal = new();
        DefaultHttpContext contexto = CriarContexto(1000, sinal.Token);
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro = new();
        GlobalExceptionMiddleware middleware = CriarMiddleware(AcimaDoLimite(), registro, ApoioDeRequestLogging.CriarClassificador(tempo));

        await middleware.InvokeAsync(contexto);

        contexto.Response.StatusCode.Should().Be(StatusCodes.Status413PayloadTooLarge);
        await ConferirCodigoNoCorpoAsync(contexto, "uniplus.requisicao.corpo_acima_do_limite");
    }

    [Fact(DisplayName = "O desligamento durante a espera faz o corpo incompleto seguir como erro, mesmo com o sinal do pedido")]
    public async Task InvokeAsync_DesligamentoDuranteAEspera_SegueComoErroInterno()
    {
        FakeTimeProvider tempo = new();
        using CancellationTokenSource sinal = new();
        using CancellationTokenSource parada = new();
        DefaultHttpContext contexto = CriarContexto(1000, sinal.Token);
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro = new();
        GlobalExceptionMiddleware middleware = CriarMiddleware(CorpoIncompleto(), registro, CriarClassificadorComDesligamento(tempo, parada.Token));

        Task execucao = middleware.InvokeAsync(contexto);
        parada.Cancel();
        sinal.Cancel();
        await execucao;

        ConferirErroInterno(contexto, registro);
    }

    private static DefaultHttpContext CriarContexto(long? tamanho, CancellationToken sinal)
    {
        DefaultHttpContext contexto = MiddlewareDeErrosDeTeste.CriarContexto();
        contexto.Request.Method = "POST";
        contexto.Request.Path = "/corpo";
        contexto.Request.ContentLength = tamanho;
        contexto.RequestAborted = sinal;
        return contexto;
    }

    private static GlobalExceptionMiddleware CriarMiddleware(BadHttpRequestException excecao,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro,
        CancelamentoPeloCliente classificador) =>
        MiddlewareDeErrosDeTeste.Criar(_ => throw excecao, registro, classificador);

    private static BadHttpRequestException CorpoIncompleto() =>
        new("corpo truncado pelo cliente", StatusCodes.Status400BadRequest);

    private static BadHttpRequestException AcimaDoLimite() =>
        new("corpo acima do limite aceito", StatusCodes.Status413PayloadTooLarge);

    private static CancelamentoPeloCliente CriarClassificadorComDesligamento(FakeTimeProvider tempo, CancellationToken parada)
    {
        IHostApplicationLifetime aplicacao = Substitute.For<IHostApplicationLifetime>();
        aplicacao.ApplicationStopping.Returns(parada);
        return new(aplicacao, tempo);
    }

    private static void ConferirCancelamentoPeloCliente(DefaultHttpContext contexto,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro)
    {
        contexto.Response.StatusCode.Should().Be(StatusCodes.Status499ClientClosedRequest);
        contexto.Response.Body.Length.Should().Be(0);
        registro.Entradas.Should().BeEmpty();
    }

    private static void ConferirErroInterno(DefaultHttpContext contexto,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> registro)
    {
        contexto.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        registro.Entradas.Should().Contain(entrada => entrada.Nivel == LogLevel.Error);
        registro.Excecoes.Should().Contain(excecao => excecao is BadHttpRequestException);
    }

    private static async Task ConferirCodigoNoCorpoAsync(DefaultHttpContext contexto, string codigo)
    {
        using JsonDocument doc = await MiddlewareDeErrosDeTeste.LerBodyAsync(contexto);
        doc.RootElement.GetProperty("code").GetString().Should().Be(codigo);
    }
}
