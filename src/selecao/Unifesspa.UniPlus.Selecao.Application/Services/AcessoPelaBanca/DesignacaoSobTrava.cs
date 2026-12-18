namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;

internal static class DesignacaoSobTrava
{
    internal static async Task<bool> ConferirAsync(IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken ct)
    {
        PermissionRequirement permissao = PermissaoSelecao.InscricoesEmitirParecerDeHomologacaoInscricao.Requisito;
        Result<ResourceContext> recurso = ato.Recurso(processoId, permissao.Sensibilidade);
        return recurso.IsSuccess && await verificador.AvaliarAsync(permissao, recurso.Value!, ct).ConfigureAwait(false) is DecisaoPermitida;
    }
}
