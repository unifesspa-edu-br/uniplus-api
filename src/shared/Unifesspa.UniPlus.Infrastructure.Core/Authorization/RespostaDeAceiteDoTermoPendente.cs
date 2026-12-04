namespace Unifesspa.UniPlus.Infrastructure.Core.Authorization;

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Authorization.Errors;
using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;

internal sealed class RespostaDeAceiteDoTermoPendente : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IDomainErrorMapper mapper = context.HttpContext.RequestServices.GetRequiredService<IDomainErrorMapper>();
        return Result.Failure(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente).ToActionResult(mapper).ExecuteResultAsync(context);
    }
}
