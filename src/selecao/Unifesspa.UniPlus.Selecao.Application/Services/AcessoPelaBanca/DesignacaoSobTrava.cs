namespace Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

internal static class DesignacaoSobTrava
{
    internal static async Task<bool> ConferirAsync(IVerificadorDeAcesso verificador, AtoAutorizadoDaBanca ato, Guid processoId, PermissionRequirement permissao, CancellationToken ct)
    {
        DecisaoDeAcesso? decisao = await PermissaoNaBanca.AvaliarAsync(verificador, ato, processoId, permissao, ct).ConfigureAwait(false);
        if (decisao is null or DecisaoPermitida) return decisao is not null;
        // Com a trava presa, o registro da recusa espera o pedido ser desfeito.
        await AmbienteDoPedido.AposDesfazerAsync(
            depois => verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, depois), ct).ConfigureAwait(false);
        return false;
    }
}
