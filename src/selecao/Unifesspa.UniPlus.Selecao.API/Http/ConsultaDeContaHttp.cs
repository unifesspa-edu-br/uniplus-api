namespace Unifesspa.UniPlus.Selecao.API.Http;

using System.Globalization;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>O que as rotas que procuram conta pelo CPF têm em comum: o corpo, o cache e a resposta ao limite.</summary>
internal static class ConsultaDeContaHttp
{
    internal const int LimiteDoCorpoEmBytes = 1024;
    internal const string DescricaoDoCacheControl = "Sempre no-store: a resposta mostra o CPF informado e dado da conta.";
    internal const string DescricaoDoCorpoAcimaDoLimite = "O corpo passa de 1 KiB (uniplus.requisicao.corpo_acima_do_limite).";
    internal const string DescricaoDoRetryAfter = "Segundos que faltam para o período do limite terminar e a pessoa poder consultar de novo.";

    // O corpo não é lido aqui: o leitor segue com a consulta e só a leitura depois da permissão consome o corpo, que segue como
    // chegou. O limite de tamanho é do servidor, e a leitura que passa dele vira a recusa 413.
    internal static LeitorDoCorpoDaConsulta LeitorDoCorpo(HttpRequest requisicao) =>
        cancellationToken => LeituraLimitadaDoCorpo.LerAsync(requisicao, LimiteDoCorpoEmBytes, cancellationToken);

    internal static Task<IActionResult> ResponderAsync<T>(
        ControllerBase controller, Func<Task<Result<T>>> consultar, Func<T, IActionResult> sucesso, IDomainErrorMapper mapper) =>
        ComOLimiteAsync(controller, async () =>
        {
            Result<T> resultado = await consultar().ConfigureAwait(false);
            return resultado.IsSuccess ? sucesso(resultado.Value!) : Recusa(controller, resultado.Errors, mapper);
        });

    /// <summary>A rota sem corpo na resposta de sucesso: o 204 da atualização do e-mail institucional.</summary>
    internal static Task<IActionResult> ResponderAsync(
        ControllerBase controller, Func<Task<Result>> responder, IDomainErrorMapper mapper) =>
        ComOLimiteAsync(controller, async () =>
        {
            Result resultado = await responder().ConfigureAwait(false);
            return resultado.IsSuccess ? controller.NoContent() : Recusa(controller, resultado.Errors, mapper);
        });

    /// <summary>Responde a toda rota que procura conta pelo CPF: sem cache, antes mesmo da consulta.</summary>
    private static async Task<IActionResult> ComOLimiteAsync(ControllerBase controller, Func<Task<IActionResult>> responder)
    {
        controller.Response.Headers.CacheControl = "no-store";
        return await responder().ConfigureAwait(false);
    }

    // O excesso do limite chega como recusa no Result, com o prazo no FieldError: o cabeçalho leva o prazo e o corpo não muda.
    private static IActionResult Recusa(ControllerBase controller, IReadOnlyList<FieldError> erros, IDomainErrorMapper mapper)
    {
        if (erros[0].TempoRestante is { } tempoRestante)
        {
            controller.Response.Headers.RetryAfter = PrazoDoRetryAfter.Segundos(tempoRestante).ToString(CultureInfo.InvariantCulture);
        }

        return Result.ValidationFailure(erros).ToActionResult(mapper);
    }
}
