namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

internal static class DesignacaoSobTrava
{
    internal static async Task<bool> ConferirAsync(IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, PermissionRequirement permissao, CancellationToken ct)
    {
        Result<ResourceContext> recurso = ato.Recurso(processoId, permissao.Sensibilidade);
        return recurso.IsSuccess && await verificador.AvaliarAsync(permissao, recurso.Value!, ct).ConfigureAwait(false) is DecisaoPermitida;
    }
}
