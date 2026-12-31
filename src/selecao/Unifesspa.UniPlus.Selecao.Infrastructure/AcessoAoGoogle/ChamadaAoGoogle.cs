namespace Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Envia uma chamada ao Google e lê a resposta. A falha vira erro, e dela só se registram o passo e o status ou o tipo
/// da causa: corpo, endereço e mensagem de exceção podem carregar token ou nome de conta.
/// </summary>
internal sealed partial class ChamadaAoGoogle(IHttpClientFactory clientes, ILogger<ChamadaAoGoogle> logger)
{
    public const string NomeDoClienteHttp = "google-acesso";

    private static readonly DomainError NaoObtido = new(
        AcessoAoGoogleErrorCodes.NaoObtido, "Não foi possível obter o acesso ao Google.");

    public async Task<Result<TResposta>> EnviarAsync<TResposta>(
        PassoDoAcessoAoGoogle passo, HttpRequestMessage requisicao, CancellationToken cancellationToken)
        where TResposta : class, IRespostaDoGoogle
    {
        using Activity? atividade = RastreamentoDoAcessoAoGoogle.Iniciar(passo);
        Result<TResposta> resultado = await ReceberAsync<TResposta>(passo, requisicao, atividade, cancellationToken)
            .ConfigureAwait(false);
        atividade?.SetStatus(resultado.IsSuccess ? ActivityStatusCode.Ok : ActivityStatusCode.Error);

        return resultado;
    }

    private async Task<Result<TResposta>> ReceberAsync<TResposta>(
        PassoDoAcessoAoGoogle passo, HttpRequestMessage requisicao, Activity? atividade, CancellationToken cancellationToken)
        where TResposta : class, IRespostaDoGoogle
    {
        try
        {
            using HttpClient cliente = clientes.CreateClient(NomeDoClienteHttp);
            using HttpResponseMessage resposta = await cliente.SendAsync(requisicao, cancellationToken).ConfigureAwait(false);

            atividade?.SetTag("http.response.status_code", (int)resposta.StatusCode);
            return await LerAsync<TResposta>(passo, resposta, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception falha) when (falha is HttpRequestException or JsonException or OperationCanceledException)
        {
            return FalharNaComunicacao<TResposta>(passo, atividade, falha, cancellationToken);
        }
    }

    private Result<T> FalharNaComunicacao<T>(
        PassoDoAcessoAoGoogle passo, Activity? atividade, Exception falha, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            atividade?.SetTag("uniplus.google.cancelado", true);
            cancellationToken.ThrowIfCancellationRequested();
        }

        return Falhar<T>(passo, falha.GetType().Name);
    }

    public Result<T> Falhar<T>(PassoDoAcessoAoGoogle passo, string causa)
    {
        LogPassoFalhou(logger, passo, causa);

        return Result<T>.Failure(NaoObtido);
    }

    private async Task<Result<TResposta>> LerAsync<TResposta>(
        PassoDoAcessoAoGoogle passo, HttpResponseMessage resposta, CancellationToken cancellationToken)
        where TResposta : class, IRespostaDoGoogle
    {
        if (!resposta.IsSuccessStatusCode)
        {
            return FalharPorStatus<TResposta>(passo, (int)resposta.StatusCode);
        }

        byte[] corpo = await resposta.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        TResposta? conteudo = JsonSerializer.Deserialize<TResposta>(corpo);

        return conteudo is { EstaCompleta: true }
            ? Result<TResposta>.Success(conteudo)
            : Falhar<TResposta>(passo, "resposta incompleta");
    }

    private Result<T> FalharPorStatus<T>(PassoDoAcessoAoGoogle passo, int status)
    {
        LogPassoFalhou(logger, passo, status.ToString(CultureInfo.InvariantCulture));
        DomainError erro = status is 408 or 429 or >= 500
            ? NaoObtido
            : new(AcessoAoGoogleErrorCodes.Recusado, "O Google recusou o acesso da integração.");
        return Result<T>.Failure(erro);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "O acesso ao Google falhou. Passo={Passo} Causa={Causa}")]
    private static partial void LogPassoFalhou(ILogger logger, PassoDoAcessoAoGoogle passo, string causa);
}
