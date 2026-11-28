namespace Unifesspa.UniPlus.Selecao.API.Http;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere o <c>If-Match</c> da retificação antes de o corpo ser lido: o MVC lê e valida o corpo antes de a action começar, e um
/// pedido sem o cabeçalho e com o corpo malformado responderia 400 em vez de 428. Roda antes do filtro de idempotência, para a
/// recusa de protocolo não ser guardada como resposta da chave. O cabeçalho malformado é 400 e o ausente é 428; o que não casa com
/// a versão vigente só se sabe depois da espera pelo bloqueio do processo.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ExigeOIfMatchDaRetificacaoAttribute : Attribute, IResourceFilter, IOrderedFilter
{
    /// <summary>Antes do filtro de idempotência, que roda na ordem padrão.</summary>
    public int Order => -1000;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaRetificacao.Exigir(CabecalhoIfMatch(context.HttpContext.Request));
        if (precondicao.IsFailure)
        {
            context.Result = precondicao.ToActionResult(context.HttpContext.RequestServices.GetRequiredService<IDomainErrorMapper>());
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }

    private static string? CabecalhoIfMatch(HttpRequest requisicao)
    {
        return requisicao.Headers.TryGetValue("If-Match", out Microsoft.Extensions.Primitives.StringValues valor) ? valor.ToString() : null;
    }
}
