namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O desfecho do acesso às análises de uma fase.</summary>
/// <param name="Analises">Só as análises das unidades em que a pessoa tem a permissão; vazia quando o acesso não é permitido.</param>
internal sealed record AnalisesAlcancadas(ResultadoDoAcesso Resultado, IReadOnlyList<AnaliseNaUnidade> Analises);

/// <summary>
/// Decide que análises de uma fase a pessoa alcança. A permissão é conferida em cada unidade que cuida das bancas de alguma análise e,
/// na fase sem análise alguma, na unidade da fase. Basta uma unidade permitir para o acesso ser permitido, só com as análises dela.
/// </summary>
public sealed class AcessoAsAnalisesDaFase(IVerificadorDeAcesso verificador, AnalisesNaVersaoVigente analises)
{
    /// <summary>
    /// Decide e registra: uma vez para cada unidade que permitiu ou, se nenhuma permitiu, a recusa de cada uma. A fase que não existe é
    /// negada sem consultar a permissão.
    /// </summary>
    /// <param name="processoId">O processo da fase.</param>
    /// <param name="faseId">A fase pedida.</param>
    /// <param name="permissao">A permissão exigida em cada unidade.</param>
    /// <param name="resource">O que se acessa, na unidade dada.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<AnalisesAlcancadas> ExigirAsync(
        Guid processoId, Guid faseId, PermissaoSelecao permissao, Func<UnidadeDaFase, ResourceContext> resource, CancellationToken cancellationToken)
    {
        AnalisesDaFasePorUnidade? daFase = await analises.PorUnidadeAsync(processoId, faseId, cancellationToken).ConfigureAwait(false);
        if (daFase is not { Unidades.Count: > 0 })
        {
            return new(ResultadoDoAcesso.Negado, []);
        }

        Dictionary<UnidadeDaFase, DecisaoDeAcesso> decisoes = [];
        foreach (UnidadeDaFase unidade in daFase.Unidades)
        {
            decisoes[unidade] = await verificador.AvaliarAsync(permissao.Requisito, resource(unidade), cancellationToken).ConfigureAwait(false);
        }

        await RegistrarAsync([.. decisoes.Values], cancellationToken).ConfigureAwait(false);
        return new(Desfecho([.. decisoes.Values]), [.. daFase.Analises.Where(analise => decisoes[analise.Unidade] is DecisaoPermitida)]);
    }

    // Numa chamada só, o registro de um pedido grava apenas a primeira das permitidas.
    private async Task RegistrarAsync(IReadOnlyList<DecisaoDeAcesso> decisoes, CancellationToken cancellationToken)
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
    private static ResultadoDoAcesso Desfecho(IReadOnlyList<DecisaoDeAcesso> decisoes) =>
        decisoes.Any(static decisao => decisao is DecisaoPermitida)
            ? ResultadoDoAcesso.Permitido
            : decisoes.Select(static decisao => decisao.Resultado)
                .FirstOrDefault(static resultado => resultado != ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado);
}
