namespace Unifesspa.UniPlus.Authorization.Decisao;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Authorization.ValueObjects;

internal static class ConferenciaDaDesignacaoNaBanca
{
    internal static async Task<CheckResult> ConferirAsync(AuthorizationSubject subject, ResourceContext resource,
        Func<Guid, VinculosDaBanca, Task<bool>> consultarDesignacao)
    {
        ArgumentNullException.ThrowIfNull(subject);
        ArgumentNullException.ThrowIfNull(resource);
        if (resource.ProcessoId is not { } processoId || resource.Banca is not { } banca)
        {
            return CheckResult.Reprovado(MotivoNegativa.ContextoObrigatorioAusente);
        }

        bool designado = await consultarDesignacao(processoId, banca).ConfigureAwait(false);
        return designado ? CheckResult.Aprovado() : CheckResult.Reprovado(MotivoNegativa.ForaDaDesignacao);
    }
}
