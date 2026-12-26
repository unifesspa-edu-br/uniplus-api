namespace Unifesspa.UniPlus.Infrastructure.Core.Idempotency;

using Cryptography;

using Errors;

using Kernel.Results;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Logging;

using Middleware;

using OpenApi;

using Persistence;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Authorization.Abstractions;

/// <summary>Executa o pedido e guarda sua resposta na transação da operação.</summary>
public sealed partial class IdempotentExecution(
    IIdempotencyStore store, IUniPlusEncryptionService encryption, IProblemTypeUriFactory problemTypeUriFactory,
    TimeProvider time, IdempotencyOptions options, ILogger<IdempotentExecution> logger, IDomainErrorMapper errorMapper)
{
    internal async Task ExecuteAsync(ResourceExecutingContext context, ResourceExecutionDelegate next, ReservaDeIdempotencia reserva, CancellationToken conexao)
    {
        HttpContext http = context.HttpContext;
        ResponseCapture captura = new(http.Response);
        await using (captura.ConfigureAwait(false))
        {
            await ExecutarECopiarAsync(context, next, reserva, captura, conexao).ConfigureAwait(false);
        }
    }

    private async Task ExecutarECopiarAsync(ResourceExecutingContext contexto, ResourceExecutionDelegate next,
        ReservaDeIdempotencia reserva, ResponseCapture captura, CancellationToken conexao)
    {
        PosseDaReserva posse = await AbrirAsync(contexto.HttpContext, reserva).ConfigureAwait(false);
        await using (posse.ConfigureAwait(false))
        {
            bool devolver;
            using (posse.Pedido.Ativar())
            {
                devolver = await ExecutarNaTransacaoAsync(contexto, next, reserva, posse, captura).ConfigureAwait(false);
            }
            if (devolver) await captura.ReturnToClientAsync(conexao).ConfigureAwait(false);
        }
    }

    private async Task<PosseDaReserva> AbrirAsync(HttpContext http, ReservaDeIdempotencia reserva)
    {
        try
        {
            return await PosseDaReserva.AbrirAsync(http.RequestServices, http.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception falha)
        {
            RegistrarFalhaNaOperacao(logger, falha, reserva.Id);
            await LiberarAsync(reserva.Id).ConfigureAwait(false);
            throw;
        }
    }

    internal async Task<bool> ExecutarNaTransacaoAsync(ResourceExecutingContext contexto, ResourceExecutionDelegate next,
        ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        try
        {
            return await ExecutarComEsperaAsync(contexto, next, reserva, posse, captura).ConfigureAwait(false);
        }
        catch (Exception falha)
        {
            RegistrarFalhaNaOperacao(logger, falha, reserva.Id);
            await LimparSemOcultarAsync(reserva, posse).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<bool> ExecutarComEsperaAsync(ResourceExecutingContext contexto, ResourceExecutionDelegate next,
        ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        try
        {
            if (!await ConfirmarPosseAsync(contexto, reserva, posse).ConfigureAwait(false)) return false;
            return await ExecutarPresoAsync(contexto, next, reserva, posse, captura).ConfigureAwait(false);
        }
        catch (Exception falha) when (Encontrar<EsperaPelaTravaEsgotadaException>(falha) is not null)
        {
            RegistrarFalhaNaOperacao(logger, falha, reserva.Id);
            await TratarEsperaLancadaAsync(contexto, falha, reserva, posse, captura).ConfigureAwait(false);
            return true;
        }
    }

    private async Task<bool> ConfirmarPosseAsync(ResourceExecutingContext contexto, ReservaDeIdempotencia reserva, PosseDaReserva posse)
    {
        if (await store.PrenderAsync(reserva.Id, contexto.HttpContext.RequestAborted).ConfigureAwait(false)) return true;
        await posse.DesfazerAsync().ConfigureAwait(false);
        DomainError erro = IdempotencyFilter.RefusalFromCache(IdempotencyOutcome.Processing)!;
        contexto.Result = Result.Failure(erro).ToActionResult(errorMapper);
        return false;
    }

    private async Task TratarEsperaLancadaAsync(ResourceExecutingContext contexto, Exception falha,
        ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        ResourceExecutedContext executado = new(contexto, contexto.Filters) { Exception = falha };
        await TratarExcecaoAsync(contexto.HttpContext, executado, reserva, posse, captura).ConfigureAwait(false);
    }

    private async Task LimparSemOcultarAsync(ReservaDeIdempotencia reserva, PosseDaReserva posse)
    {
        try
        {
            await DesfazerELiberarAsync(reserva, posse).ConfigureAwait(false);
        }
        catch (Exception falha)
        {
            RegistrarFalhaAoLiberar(logger, falha, reserva.Id);
        }
    }

    private async Task<bool> ExecutarPresoAsync(ResourceExecutingContext contexto, ResourceExecutionDelegate next,
        ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        ResourceExecutedContext executado = await next().ConfigureAwait(false);
        if (executado.Exception is not null && !executado.ExceptionHandled)
        {
            await TratarExcecaoAsync(contexto.HttpContext, executado, reserva, posse, captura).ConfigureAwait(false);
            return executado.ExceptionHandled;
        }
        if (DeveLiberar(executado, contexto.HttpContext.Response.StatusCode, posse.Pedido.DeveGravarMesmoNaRecusa))
            await DesfazerEExecutarAcoesAsync(reserva, posse).ConfigureAwait(false);
        else
            await ConfirmarAsync(contexto.HttpContext, reserva, posse, captura).ConfigureAwait(false);
        return true;
    }

    private async Task ConfirmarAsync(HttpContext http, ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        await GuardarAsync(http, reserva, captura, exigirLinha: true).ConfigureAwait(false);
        await posse.Pedido.ConfirmarSemEnviarAsync(http.RequestAborted).ConfigureAwait(false);
        await DepoisDeConfirmarAsync(reserva, posse).ConfigureAwait(false);
    }

    private async Task TratarExcecaoAsync(HttpContext http, ResourceExecutedContext executado,
        ReservaDeIdempotencia reserva, PosseDaReserva posse, ResponseCapture captura)
    {
        if (Encontrar<EsperaPelaTravaEsgotadaException>(executado.Exception!) is null)
        {
            await DesfazerELiberarAsync(reserva, posse).ConfigureAwait(false);
            return;
        }
        await posse.DesfazerAsync().ConfigureAwait(false);
        await RespostaDaEsperaEsgotadaPelaTrava.EscreverAsync(http, problemTypeUriFactory).ConfigureAwait(false);
        await GuardarAsync(http, reserva, captura, exigirLinha: false).ConfigureAwait(false);
        executado.ExceptionHandled = true;
    }

    private async Task GuardarAsync(HttpContext http, ReservaDeIdempotencia reserva, ResponseCapture captura, bool exigirLinha)
    {
        byte[] corpo = await CifrarAsync(http, captura).ConfigureAwait(false);
        int linhas = await store.CompleteAsync(reserva.Id, http.Response.StatusCode, StoredResponse.SerializeHeaders(http.Response),
            corpo, reserva.ExpiraEm, http.RequestAborted).ConfigureAwait(false);
        if (exigirLinha && linhas != 1) throw new InvalidOperationException("A reserva não pertence mais ao pedido.");
    }

    internal async Task<byte[]> CifrarAsync(HttpContext http, ResponseCapture captura)
    {
        http.RequestAborted.ThrowIfCancellationRequested();
        Task<byte[]> cifra = encryption.EncryptAsync(IdempotencyOptions.EncryptionKeyName, captura.Content(), http.RequestAborted);
        return await cifra.WaitAsync(options.PrazoDaCifra, time, http.RequestAborted).ConfigureAwait(false);
    }

    // As ações rodam com a trava e a chave já soltas, e a falha de uma delas sobe antes de a recusa sair. O pedido que o cliente
    // abandona não as interrompe.
    private async Task DesfazerEExecutarAcoesAsync(ReservaDeIdempotencia reserva, PosseDaReserva posse)
    {
        await DesfazerELiberarAsync(reserva, posse).ConfigureAwait(false);
        foreach (Func<CancellationToken, Task> acao in posse.Pedido.AcoesAposDesfazer)
        {
            await acao(CancellationToken.None).ConfigureAwait(false);
        }
    }

    private async Task DesfazerELiberarAsync(ReservaDeIdempotencia reserva, PosseDaReserva posse)
    {
        try
        {
            await posse.DesfazerAsync().ConfigureAwait(false);
        }
        finally
        {
            await LiberarAsync(reserva.Id).ConfigureAwait(false);
        }
    }

    private async Task LiberarAsync(Guid reservaId)
    {
        try
        {
            await store.DeleteAsync(reservaId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception falha)
        {
            RegistrarFalhaAoLiberar(logger, falha, reservaId);
        }
    }

    private async Task DepoisDeConfirmarAsync(ReservaDeIdempotencia reserva, PosseDaReserva posse)
    {
        using IDisposable suspensao = AmbienteDoPedido.Suspender();
        await ExecutarDepoisAsync(() => posse.DisposeAsync().AsTask(), reserva.Id).ConfigureAwait(false);
        foreach (Func<CancellationToken, Task> acao in posse.Pedido.AcoesAposConfirmar)
        {
            await ExecutarDepoisAsync(() => acao(CancellationToken.None), reserva.Id).ConfigureAwait(false);
        }
        await ExecutarDepoisAsync(posse.Pedido.EnviarAsync, reserva.Id).ConfigureAwait(false);
    }

    private async Task ExecutarDepoisAsync(Func<Task> acao, Guid reservaId)
    {
        try
        {
            await acao().ConfigureAwait(false);
        }
        catch (Exception falha)
        {
            RegistrarFalhaDepoisDaConfirmacao(logger, falha, reservaId);
        }
    }

    private static bool DeveLiberar(ResourceExecutedContext executado, int status, bool gravarMesmoNaRecusa) =>
        executado.Canceled || !((status >= 200 && status < 300) || (status >= 400 && status < 500 && (gravarMesmoNaRecusa || executado.Result is RespostaDeRecusaAposGravacao)));

    private static T? Encontrar<T>(Exception falha) where T : Exception
    {
        for (Exception? atual = falha; atual is not null; atual = atual.InnerException)
            if (atual is T encontrada) return encontrada;
        return null;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha na operação da reserva {ReservaId}.")]
    private static partial void RegistrarFalhaNaOperacao(ILogger logger, Exception falha, Guid reservaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Não foi possível liberar a reserva {ReservaId}.")]
    private static partial void RegistrarFalhaAoLiberar(ILogger logger, Exception falha, Guid reservaId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Falha após confirmar a reserva {ReservaId}.")]
    private static partial void RegistrarFalhaDepoisDaConfirmacao(ILogger logger, Exception falha, Guid reservaId);
}
