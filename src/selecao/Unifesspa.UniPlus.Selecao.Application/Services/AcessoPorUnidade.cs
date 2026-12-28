namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Decide e registra uma permissão em várias unidades: basta uma permitir.</summary>
internal static class AcessoPorUnidade
{
    internal static async Task<Dictionary<UnidadeDaFase, DecisaoDeAcesso>> DecidirAsync(
        IVerificadorDeAcesso verificador, IReadOnlyList<UnidadeDaFase> unidades, PermissaoSelecao permissao,
        Func<UnidadeDaFase, ResourceContext> resource, CancellationToken cancellationToken)
    {
        Dictionary<UnidadeDaFase, DecisaoDeAcesso> decisoes = [];
        foreach (UnidadeDaFase unidade in unidades)
        {
            decisoes[unidade] = await verificador.AvaliarAsync(permissao.Requisito, resource(unidade), cancellationToken).ConfigureAwait(false);
        }

        await RegistrarAsync(verificador, [.. decisoes.Values], cancellationToken).ConfigureAwait(false);
        return decisoes;
    }

    // Numa chamada só, o registro de um pedido grava apenas a primeira das permitidas.
    private static async Task RegistrarAsync(
        IVerificadorDeAcesso verificador, IReadOnlyList<DecisaoDeAcesso> decisoes, CancellationToken cancellationToken)
    {
        DecisaoPermitida[] permitidas = [.. decisoes.OfType<DecisaoPermitida>()];
        foreach (DecisaoPermitida permitida in permitidas)
        {
            await verificador.RegistrarDesfechoAsync([permitida], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        if (permitidas.Length == 0)
        {
            await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }
    }

    // Sem unidade que permita, a recusa que diz mais à pessoa vence a que só nega.
    internal static ResultadoDoAcesso Desfecho(IReadOnlyList<DecisaoDeAcesso> decisoes) =>
        decisoes.Any(static decisao => decisao is DecisaoPermitida)
            ? ResultadoDoAcesso.Permitido
            : decisoes.Select(static decisao => decisao.Resultado)
                .FirstOrDefault(static resultado => resultado != ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado);
}
