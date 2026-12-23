namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;

/// <summary>
/// Observa onde o servidor guardou o que leu do corpo: os fluxos que o ASP.NET Core cria para a segunda leitura são
/// registrados para descarte na resposta, e cada um diz o seu tamanho e se ficou em memória ou foi a arquivo temporário.
/// </summary>
internal sealed class GuardaDoCorpoObservada : IStartupFilter
{
    private readonly List<(long Tamanho, bool EmMemoria)> _guardados = [];

    public IReadOnlyList<(long Tamanho, bool EmMemoria)> Guardados => _guardados;

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(ObservarAsync);
        next(app);
    };

    private async Task ObservarAsync(HttpContext context, RequestDelegate next)
    {
        RespostaObservada resposta = new(context.Features.GetRequiredFeature<IHttpResponseFeature>());
        context.Features.Set<IHttpResponseFeature>(resposta);
        await next(context);
        _guardados.AddRange(resposta.Guardados.Select(static guardado => (guardado.Length, guardado.InMemory)));
    }

    private sealed class RespostaObservada(IHttpResponseFeature servidor) : IHttpResponseFeature
    {
        public List<FileBufferingReadStream> Guardados { get; } = [];

        public int StatusCode { get => servidor.StatusCode; set => servidor.StatusCode = value; }

        public string? ReasonPhrase { get => servidor.ReasonPhrase; set => servidor.ReasonPhrase = value; }

        public IHeaderDictionary Headers { get => servidor.Headers; set => servidor.Headers = value; }

        [Obsolete("Membro da interface do servidor; a resposta usa IHttpResponseBodyFeature.")]
        public Stream Body { get => servidor.Body; set => servidor.Body = value; }

        public bool HasStarted => servidor.HasStarted;

        public void OnStarting(Func<object, Task> callback, object state) => servidor.OnStarting(callback, state);

        public void OnCompleted(Func<object, Task> callback, object state)
        {
            if (state is FileBufferingReadStream guardado)
            {
                Guardados.Add(guardado);
            }

            servidor.OnCompleted(callback, state);
        }
    }
}
