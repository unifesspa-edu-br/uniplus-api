namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>Se a pessoa conduz o trabalho da banca: a presidência, a vice-presidência ou quem substitui uma delas, com a permissão de conduzir.</summary>
internal static class ConducaoDaBanca
{
    /// <summary>A decisão que permite a condução, sem a registrar, ou nula quando a pessoa não conduz a banca.</summary>
    internal static async Task<DecisaoPermitida?> DecidirAsync(
        IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        PermissionRequirement conduzir = PermissaoSelecao.AvaliacoesConduzir.Requisito;
        Result<ResourceContext> recurso = ato.Recurso(processoId, conduzir.Sensibilidade);
        return recurso.IsSuccess
            ? await verificador.AvaliarAsync(conduzir, recurso.Value!, cancellationToken).ConfigureAwait(false) as DecisaoPermitida
            : null;
    }
}
