namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using System.Text;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Infrastructure.Core.Idempotency;
using Unifesspa.UniPlus.Infrastructure.Core.Middleware;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Logging;

public sealed class PedidoCanceladoPeloClienteNoMiddlewareTests
{
    public static TheoryData<string, int> Casos => new()
    {
        { "pedido", 499 }, { "vazio", 500 }, { "vinculado", 500 }, { "outro", 500 },
        { "nao abortado", 500 }, { "desligamento", 500 }, { "banco", 500 },
        { "envolvida", 500 }, { "agregado", 500 }, { "io", 500 }, { "limite", 413 }, { "registro", 503 },
        { "corpo incompleto", 499 }, { "corpo incompleto sem sinal", 500 }, { "corpo incompleto no desligamento", 500 },
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task InvokeAsync_CasosDeCancelamento_ClassificaPelaExcecaoExterna(string caso, int status)
    {
        using CenarioDeCancelamento cenario = new(caso);
        DefaultHttpContext contexto = CriarContexto(cenario.Token);
        var erros = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware>();
        var pedidos = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware>();
        await CriarPipeline(cenario, erros, pedidos).InvokeAsync(contexto);
        contexto.Response.StatusCode.Should().Be(status);
        VerificarResultado(contexto, erros, pedidos, status);
    }

    [Fact]
    public async Task InvokeAsync_ClienteDesconectadoEPrazoEsgotado_RegistraErro()
    {
        using CancellationTokenSource conexao = new();
        DefaultHttpContext contexto = CriarContexto(conexao.Token);
        FakeTimeProvider tempo = new();
        var coletor = new MarcacaoDoErroDeCancelamentoTests.Coletor();
        using Logger logger = MarcacaoDoErroDeCancelamentoTests.CriarLogger(coletor);
        using SerilogLoggerFactory fabrica = new(logger);
        RequestDelegate proximo = http => ExecutarAteOPrazo(http, conexao, tempo);
        await CriarPipeline(proximo, ApoioDeRequestLogging.CriarClassificador(),
            fabrica.CreateLogger<GlobalExceptionMiddleware>(), fabrica.CreateLogger<RequestLoggingMiddleware>()).InvokeAsync(contexto);
        contexto.RequestAborted.Should().Be(conexao.Token);
        contexto.Response.StatusCode.Should().Be(500);
        VerificarEventosDeErro(coletor.Eventos);
    }

    private static Task ExecutarAteOPrazo(HttpContext contexto, CancellationTokenSource conexao, FakeTimeProvider tempo)
    {
        TimeSpan prazo = TimeSpan.FromMinutes(5);
        using PedidoSemCancelamentoPeloCliente pedido = new(contexto, prazo, tempo);
        conexao.Cancel();
        contexto.RequestAborted.IsCancellationRequested.Should().BeFalse();
        tempo.Advance(prazo);
        contexto.RequestAborted.IsCancellationRequested.Should().BeTrue();
        throw new OperationCanceledException(contexto.RequestAborted);
    }

    private static void VerificarEventosDeErro(List<LogEvent> eventos)
    {
        eventos.Should().HaveCount(2).And.OnlyContain(evento => evento.Level == LogEventLevel.Error);
        eventos.Should().ContainSingle(evento => evento.Exception is OperationCanceledException);
        eventos.Should().ContainSingle(evento => evento.Exception == null);
    }

    private static void VerificarResultado(DefaultHttpContext contexto,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> erros,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware> pedidos, int status)
    {
        if (status != 499)
        {
            VerificarRegistrosDeErro(erros, pedidos, status);
            return;
        }
        contexto.Response.Body.Length.Should().Be(0);
        erros.Entradas.Should().BeEmpty();
        VerificarRegistroDeCancelamento(pedidos, "/teste");
        pedidos.Entradas.Single().Mensagem.Should().Contain("499");
    }

    private static void VerificarRegistrosDeErro(
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware> erros,
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware> pedidos, int status)
    {
        LogLevel nivel = status == 413 ? LogLevel.Warning : LogLevel.Error;
        erros.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(nivel);
        pedidos.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(nivel);
    }

    [Fact]
    public async Task InvokeAsync_RespostaIniciadaAoCancelar_PreservaStatusECorpo()
    {
        using CenarioDeCancelamento cenario = new("pedido");
        DefaultHttpContext contexto = CriarContexto(cenario.Token);
        contexto.Features.Set<IHttpResponseFeature>(new RespostaIniciada { StatusCode = 202 });
        byte[] corpo = await PrepararCorpoDaRespostaAsync(contexto);
        var erros = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware>();
        var pedidos = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware>();
        await CriarPipeline(cenario, erros, pedidos).InvokeAsync(contexto);
        contexto.Response.StatusCode.Should().Be(202);
        ((MemoryStream)contexto.Response.Body).ToArray().Should().Equal(corpo);
        erros.Entradas.Should().BeEmpty();
        VerificarRegistroDeCancelamento(pedidos, "/teste");
    }

    [Fact]
    public async Task InvokeAsync_Resposta503IniciadaAoCancelar_RegistraErroDoPedido()
    {
        using CenarioDeCancelamento cenario = new("pedido");
        DefaultHttpContext contexto = CriarContexto(cenario.Token);
        contexto.Features.Set<IHttpResponseFeature>(new RespostaIniciada { StatusCode = 503 });
        var erros = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<GlobalExceptionMiddleware>();
        var pedidos = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware>();
        await CriarPipeline(cenario, erros, pedidos).InvokeAsync(contexto);
        contexto.Response.StatusCode.Should().Be(503);
        erros.Entradas.Should().BeEmpty();
        pedidos.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Error);
    }

    private static void VerificarRegistroDeCancelamento(
        MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware> pedidos, string caminho)
    {
        (LogLevel Nivel, string Mensagem) entrada = pedidos.Entradas.Should().ContainSingle().Subject;
        entrada.Nivel.Should().Be(LogLevel.Information);
        entrada.Mensagem.Should().Contain("cancelado pelo cliente").And.Contain("GET").And.Contain(caminho);
        pedidos.Excecoes.Should().BeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_Status499SemDecisao_RegistraAviso()
    {
        using CenarioDeCancelamento cenario = new("pedido");
        DefaultHttpContext contexto = CriarContexto(cenario.Token);
        var pedidos = new MiddlewareDoLimiteDeTeste.RegistroEmMemoria<RequestLoggingMiddleware>();
        IOptions<RequestLoggingOptions> opcoes = Options.Create(new RequestLoggingOptions());
        var middleware = new RequestLoggingMiddleware(c => { c.Response.StatusCode = 499; return Task.CompletedTask; },
            pedidos, new QueryStringMasker(opcoes), opcoes, cenario.Classificador);
        await middleware.InvokeAsync(contexto);
        pedidos.Entradas.Should().ContainSingle().Which.Nivel.Should().Be(LogLevel.Warning);
    }

    private static async Task<byte[]> PrepararCorpoDaRespostaAsync(DefaultHttpContext contexto)
    {
        byte[] corpo = Encoding.UTF8.GetBytes("resposta iniciada");
        await contexto.Response.Body.WriteAsync(corpo);
        return corpo;
    }

    private static DefaultHttpContext CriarContexto(CancellationToken token)
    {
        DefaultHttpContext contexto = MiddlewareDeErrosDeTeste.CriarContexto();
        contexto.Request.Method = "GET";
        contexto.Request.Path = "/teste";
        contexto.RequestAborted = token;
        return contexto;
    }

    private static RequestLoggingMiddleware CriarPipeline(CenarioDeCancelamento cenario,
        ILogger<GlobalExceptionMiddleware> erros,
        ILogger<RequestLoggingMiddleware> pedidos) =>
        CriarPipeline(_ => throw cenario.Excecao, cenario.Classificador, erros, pedidos);

    private static RequestLoggingMiddleware CriarPipeline(RequestDelegate proximo, CancelamentoPeloCliente classificador,
        ILogger<GlobalExceptionMiddleware> erros, ILogger<RequestLoggingMiddleware> pedidos)
    {
        GlobalExceptionMiddleware global = MiddlewareDeErrosDeTeste.Criar(proximo, erros, classificador);
        IOptions<RequestLoggingOptions> opcoes = Options.Create(new RequestLoggingOptions());
        return new RequestLoggingMiddleware(global.InvokeAsync, pedidos, new QueryStringMasker(opcoes), opcoes, classificador);
    }

    private sealed class RespostaIniciada : HttpResponseFeature
    {
        public override bool HasStarted => true;
    }
}

internal sealed class CenarioDeCancelamento : IDisposable
{
    private readonly CancellationTokenSource _pedido = new();
    private readonly CancellationTokenSource _outro = new();
    private readonly CancellationTokenSource _parada = new();
    private readonly CancellationTokenSource _vinculado;

    internal CenarioDeCancelamento(string caso)
    {
        _vinculado = CancellationTokenSource.CreateLinkedTokenSource(_pedido.Token, _outro.Token);
        _outro.Cancel();
        PrepararCancelamentos(caso);
        IHostApplicationLifetime aplicacao = Substitute.For<IHostApplicationLifetime>();
        aplicacao.ApplicationStopping.Returns(_parada.Token);
        Classificador = new CancelamentoPeloCliente(aplicacao, TimeProvider.System);
        Excecao = CriarExcecao(caso);
    }

    private void PrepararCancelamentos(string caso)
    {
        if (caso != "nao abortado" && caso != "corpo incompleto sem sinal")
        {
            _pedido.Cancel();
        }
        if (caso == "desligamento" || caso == "corpo incompleto no desligamento")
        {
            _parada.Cancel();
        }
    }

    internal CancellationToken Token => _pedido.Token;
    internal CancelamentoPeloCliente Classificador { get; }
    internal Exception Excecao { get; }

    private Exception CriarExcecao(string caso) => caso switch
    {
        "vazio" => new OperationCanceledException(),
        "vinculado" => new OperationCanceledException(_vinculado.Token),
        "outro" => new OperationCanceledException(_outro.Token),
        "banco" => new DbUpdateException("falha", new OperationCanceledException(Token)),
        "envolvida" => new InvalidOperationException("falha", new OperationCanceledException(Token)),
        "agregado" => new AggregateException(new OperationCanceledException(Token), new IOException()),
        "io" => new IOException(),
        "limite" => new BadHttpRequestException("limite", 413),
        "corpo incompleto" or "corpo incompleto sem sinal" or "corpo incompleto no desligamento" =>
            new BadHttpRequestException("corpo", 400),
        "registro" => new RegistroDeAcessoNaoGravadoException(new OperationCanceledException(Token)),
        _ => new OperationCanceledException(Token),
    };

    public void Dispose()
    {
        _vinculado.Dispose();
        _pedido.Dispose();
        _outro.Dispose();
        _parada.Dispose();
    }
}
