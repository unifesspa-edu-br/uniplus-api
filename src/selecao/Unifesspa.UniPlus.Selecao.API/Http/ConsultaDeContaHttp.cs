namespace Unifesspa.UniPlus.Selecao.API.Http;

using System.Globalization;

using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Infrastructure.Core.CorpoDaRequisicao;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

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
        ControllerBase controller, Func<Task<Result<T>>> consultar, IDomainErrorMapper mapper) =>
        ComOLimiteAsync(
            controller,
            async () =>
            {
                Result<T> resultado = await consultar().ConfigureAwait(false);
                return resultado.IsSuccess ? controller.Ok(resultado.Value) : resultado.ToActionResult(mapper);
            },
            mapper);

    /// <summary>Responde a toda rota que procura conta pelo CPF: sem cache, e o excesso do limite com o prazo para voltar.</summary>
    internal static async Task<IActionResult> ComOLimiteAsync(
        ControllerBase controller, Func<Task<IActionResult>> responder, IDomainErrorMapper mapper)
    {
        controller.Response.Headers.CacheControl = "no-store";
        try
        {
            return await responder().ConfigureAwait(false);
        }
        catch (LimiteDeConsultasExcedidoException excedido)
        {
            controller.Response.Headers.RetryAfter = SegundosParaTentarDeNovo(excedido.TempoRestante).ToString(CultureInfo.InvariantCulture);
            return Result.Failure(ConsultaDeContaErrors.LimiteDeConsultasExcedido()).ToActionResult(mapper);
        }
    }

    // O prazo sobe para o segundo inteiro seguinte: a pessoa que espera o valor informado já encontra o período vencido.
    private static long SegundosParaTentarDeNovo(TimeSpan tempoRestante) => Math.Max(1, (long)Math.Ceiling(tempoRestante.TotalSeconds));
}
