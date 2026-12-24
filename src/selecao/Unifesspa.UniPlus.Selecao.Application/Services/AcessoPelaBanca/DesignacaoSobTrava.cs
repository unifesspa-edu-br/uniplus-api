namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

internal static class DesignacaoSobTrava
{
    internal static async Task<bool> ConferirAsync(IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, PermissionRequirement permissao, CancellationToken ct) =>
        await PermissaoNaBanca.DecidirAsync(verificador, ato, processoId, permissao, ct).ConfigureAwait(false) is not null;
}
