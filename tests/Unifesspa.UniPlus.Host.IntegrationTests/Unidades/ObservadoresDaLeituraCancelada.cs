namespace Unifesspa.UniPlus.Host.IntegrationTests.Unidades;

using System.Data.Common;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore.Diagnostics;

internal sealed class ComandoDaLeituraCancelada : DbCommandInterceptor
{
    public TaskCompletionSource Cancelado { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override Task CommandCanceledAsync(DbCommand command, CommandEndEventData eventData, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("organizacao.unidades", StringComparison.OrdinalIgnoreCase) ||
            command.CommandText.Contains("\"organizacao\".\"unidades\"", StringComparison.OrdinalIgnoreCase))
        {
            Cancelado.TrySetResult();
        }
        return Task.CompletedTask;
    }
}

internal sealed class FimDaLeituraCancelada(string rastro) : IStartupFilter
{
    public TaskCompletionSource<(bool Abortado, int Status, long Corpo)> Concluido { get; } =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(ObservarAsync);
        next(app);
    };

    private async Task ObservarAsync(HttpContext contexto, RequestDelegate next)
    {
        if (!contexto.Request.Headers.TraceParent.ToString().Contains(rastro, StringComparison.Ordinal))
        {
            await next(contexto);
            return;
        }
        await ObservarPedidoAsync(contexto, next);
    }

    private async Task ObservarPedidoAsync(HttpContext contexto, RequestDelegate next)
    {
        Stream original = contexto.Response.Body;
        await using MemoryStream corpo = new();
        contexto.Response.Body = corpo;
        try
        {
            await next(contexto);
        }
        finally
        {
            Concluido.TrySetResult((contexto.RequestAborted.IsCancellationRequested, contexto.Response.StatusCode, corpo.Length));
            contexto.Response.Body = original;
        }
    }
}
