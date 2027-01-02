namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Application.Permissoes;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;

/// <summary>
/// A decisão da leitura das providências, no detalhe, na fila e na trilha da concessão (ADR-0153). A permissão que
/// autorizou é a que nomeia cada registro: administrar, se a pessoa a tem, senão solicitar. A permissão pode ter deixado
/// de valer depois do filtro da borda, e o dado não sai sem ela. A recusa é gravada quando a pessoa pediu a providência
/// ou a fila; na trilha da concessão, a providência só é omitida.
/// </summary>
internal static class AcessoAProvidencia
{
    private static readonly PermissionRequirement Administrar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ConcessoesAdministrar).Requisito;

    private static readonly PermissionRequirement Solicitar =
        CatalogoDePermissoes<PermissaoAutorizacao>.Obter(PermissaoAutorizacao.ProvidenciasSolicitar).Requisito;

    /// <summary>
    /// As providências que entram na trilha da concessão: todas, registradas antes de a resposta sair, ou nenhuma, sem
    /// registro de recusa, porque a pessoa pediu a concessão, e não as providências. A falha do registro lança, e a
    /// resposta é 503.
    /// </summary>
    public static async Task<IReadOnlyList<T>> LiberarAsync<T>(
        IVerificadorDeAcesso verificador, IReadOnlyList<T> providencias, CancellationToken cancellationToken)
        where T : IIdentificavel
    {
        ArgumentNullException.ThrowIfNull(providencias);

        if (providencias.Count == 0)
        {
            return [];
        }

        DecisaoPermitida? permitida = (await AvaliarLeituraAsync(verificador, providenciaId: null, cancellationToken).ConfigureAwait(false)).Permitida;
        if (permitida is null) return [];

        await RegistrarLeituraAsync(verificador, permitida, providencias, cancellationToken).ConfigureAwait(false);
        return providencias;
    }

    /// <summary>A decisão de quem pediu a providência ou a fila: sem permissão, grava as duas recusas.</summary>
    /// <param name="providenciaId">A providência lida; nulo na fila e na providência que não existe.</param>
    public static async Task<(DecisaoPermitida? Permitida, ResultadoDoAcesso Resultado)> DecidirLeituraAsync(
        IVerificadorDeAcesso verificador, Guid? providenciaId, CancellationToken cancellationToken)
    {
        (DecisaoPermitida? permitida, ResultadoDoAcesso resultado, IReadOnlyList<DecisaoDeAcesso> decisoes) =
            await AvaliarLeituraAsync(verificador, providenciaId, cancellationToken).ConfigureAwait(false);
        if (permitida is null)
        {
            await verificador.RegistrarDesfechoAsync(decisoes, IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        }

        return (permitida, resultado);
    }

    /// <summary>Um registro por providência exibida, pela permissão que autorizou; sem providência, nada se grava.</summary>
    public static Task RegistrarLeituraAsync<T>(
        IVerificadorDeAcesso verificador, DecisaoPermitida permitida, IReadOnlyList<T> providencias, CancellationToken cancellationToken)
        where T : IIdentificavel =>
        providencias.Count == 0
            ? Task.CompletedTask
            : verificador.RegistrarParaCadaAsync(
                permitida, ResourceTiposAutorizacao.Providencia, [.. providencias.Select(static p => p.Id)], cancellationToken: cancellationToken);

    // Administrar, se a pessoa a tem, senão solicitar, sem gravar: os totais das filas e a trilha só perguntam.
    internal static async Task<(DecisaoPermitida? Permitida, ResultadoDoAcesso Resultado, IReadOnlyList<DecisaoDeAcesso> Decisoes)> AvaliarLeituraAsync(
        IVerificadorDeAcesso verificador, Guid? providenciaId, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso leitura = await AvaliarAsync(verificador, Administrar, providenciaId, cancellationToken).ConfigureAwait(false);

        DecisaoDeAcesso alternativa = leitura is DecisaoPermitida ? leitura
            : await AvaliarAsync(verificador, Solicitar, providenciaId, cancellationToken).ConfigureAwait(false);
        return (leitura as DecisaoPermitida ?? alternativa as DecisaoPermitida,
            DesfechoCombinadoDoAcesso.De([leitura, alternativa]), [leitura, alternativa]);
    }

    private static Task<DecisaoDeAcesso> AvaliarAsync(
        IVerificadorDeAcesso verificador, PermissionRequirement permissao, Guid? providenciaId, CancellationToken cancellationToken) =>
        verificador.AvaliarAsync(
            permissao,
            ResourceContext.From(ResourceTiposAutorizacao.Providencia, permissao.Sensibilidade, resourceId: providenciaId).Value,
            cancellationToken);
}
