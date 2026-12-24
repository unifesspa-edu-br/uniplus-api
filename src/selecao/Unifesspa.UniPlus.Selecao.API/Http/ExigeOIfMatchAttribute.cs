namespace Unifesspa.UniPlus.Selecao.API.Http;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Confere o <c>If-Match</c> antes de o corpo ser lido: o MVC lê e valida o corpo antes de a action começar, e um pedido sem o
/// cabeçalho e com o corpo malformado responderia 400 em vez de 428. Roda antes do filtro de idempotência, para a recusa de
/// protocolo não ser guardada como resposta da chave. O cabeçalho malformado é 400 e o ausente é 428; se o ETag é o atual só se
/// sabe depois da espera pelos bloqueios.
/// </summary>
public abstract class ExigeOIfMatchAttribute : Attribute, IResourceFilter, IOrderedFilter
{
    /// <summary>Antes do filtro de idempotência, que roda na ordem padrão.</summary>
    public int Order => -1000;

    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        Result<PrecondicaoIfMatch> precondicao = Exigir(CabecalhoIfMatch(context.HttpContext.Request));
        if (precondicao.IsFailure)
        {
            context.Result = precondicao.ToActionResult(context.HttpContext.RequestServices.GetRequiredService<IDomainErrorMapper>());
        }
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }

    /// <summary>A recusa do cabeçalho malformado ou ausente, na linguagem da operação.</summary>
    private protected abstract Result<PrecondicaoIfMatch> Exigir(string? ifMatch);

    private static string? CabecalhoIfMatch(HttpRequest requisicao)
    {
        return requisicao.Headers.TryGetValue("If-Match", out Microsoft.Extensions.Primitives.StringValues valor) ? valor.ToString() : null;
    }
}
