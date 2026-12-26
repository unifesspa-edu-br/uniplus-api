namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Se a pessoa tem a permissão nesta banca.</summary>
internal static class PermissaoNaBanca
{
    /// <returns>A decisão que permite, sem a registrar, ou nula quando a pessoa não tem a permissão na banca.</returns>
    internal static async Task<DecisaoPermitida?> DecidirAsync(
        IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, PermissionRequirement permissao,
        CancellationToken cancellationToken)
    {
        Result<ResourceContext> recurso = ato.Recurso(processoId, permissao.Sensibilidade);
        return recurso.IsSuccess
            ? await verificador.AvaliarAsync(permissao, recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida
            : null;
    }
}
