namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using System.Net;
using System.Text;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

internal sealed class AcessoFalso : IAcessoAoGoogle
{
    public Result<string> Resposta { get; set; } = Result<string>.Success("token");
    public List<IReadOnlyCollection<string>> Escopos { get; } = [];
    public Task<Result<string>> ObterTokenDeAcessoAsync(IReadOnlyCollection<string> escopos, CancellationToken cancellationToken)
    {
        Escopos.Add(escopos);
        return Task.FromResult(Resposta);
    }
}

internal sealed class Registro<T> : ILogger<T>
{
    public List<string> Mensagens { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
        Mensagens.Add(formatter(state, exception));
}

internal sealed class Manipulador : HttpMessageHandler
{
    public Exception? Falha { get; set; }
    public Exception? FalhaNoPatch { get; set; }
    public Queue<(HttpStatusCode Codigo, string Corpo)> Respostas { get; } = new();
    public List<HttpMethod> Metodos { get; } = [];
    public List<string> Enderecos { get; } = [];
    public List<string> Corpos { get; } = [];
    public List<string?> Tokens { get; } = [];
    public List<string?> Autorizacoes { get; } = [];
    public List<string?> Versoes { get; } = [];
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
    {
        if (Falha is not null) throw Falha;
        Metodos.Add(pedido.Method);
        Enderecos.Add(pedido.RequestUri!.PathAndQuery);
        Corpos.Add(pedido.Content is null ? "" : await pedido.Content.ReadAsStringAsync(ct));
        pedido.Options.TryGetValue(AutorizacaoNoEnvio.TokenDoPortador, out string? token);
        Tokens.Add(token);
        Autorizacoes.Add(pedido.Headers.Authorization?.ToString());
        Versoes.Add(pedido.Headers.TryGetValues("If-Match", out IEnumerable<string>? valores) ? valores.Single() : null);
        if (pedido.Method == HttpMethod.Patch && FalhaNoPatch is not null) throw FalhaNoPatch;
        (HttpStatusCode codigo, string corpo) = Respostas.Dequeue();
        return new(codigo) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
    }
}
