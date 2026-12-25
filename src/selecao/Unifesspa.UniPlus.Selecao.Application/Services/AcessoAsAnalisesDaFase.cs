namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>O desfecho do acesso às análises de uma fase.</summary>
/// <param name="FaseChave">A chave da fase; nula quando a fase não existe ou não tem unidade em que decidir.</param>
/// <param name="Analises">Só as análises das unidades em que a pessoa tem a permissão; vazia quando o acesso não é permitido.</param>
internal sealed record AnalisesAlcancadas(ResultadoDoAcesso Resultado, string? FaseChave, IReadOnlyList<AnaliseNaUnidade> Analises);

/// <summary>O desfecho do acesso às análises do processo inteiro.</summary>
/// <param name="Analises">Só as análises das unidades em que a pessoa tem a permissão; nula quando não há unidade em que decidir.</param>
internal sealed record AnalisesAlcancadasNoProcesso(ResultadoDoAcesso Resultado, AnalisesDoProcessoPorUnidade? Analises);

/// <summary>
/// Decide que análises de uma fase, ou do processo inteiro, a pessoa alcança. A permissão é conferida em cada unidade que cuida das bancas
/// de alguma análise e, sem análise alguma, na unidade de cada fase pedida. Basta uma unidade permitir para o acesso ser permitido, só com
/// as análises dela.
/// </summary>
public sealed class AcessoAsAnalisesDaFase(AnalisesNaVersaoVigente analises)
{
    /// <summary>
    /// Decide e registra: uma vez para cada unidade que permitiu ou, se nenhuma permitiu, a recusa de cada uma. A fase que não existe é
    /// negada sem consultar a permissão.
    /// </summary>
    /// <param name="verificador">Quem decide a permissão e registra o desfecho.</param>
    /// <param name="rota">O processo e a fase pedidos.</param>
    /// <param name="contam">Quais análises contam. A unidade que só cuida das demais não é consultada nem dá acesso.</param>
    /// <param name="permissao">A permissão exigida em cada unidade.</param>
    /// <param name="resource">O que se acessa, na unidade dada.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<AnalisesAlcancadas> ExigirAsync(
        IVerificadorDeAcesso verificador, (Guid ProcessoId, Guid FaseId) rota, Func<AnaliseComBancas, bool> contam,
        PermissaoSelecao permissao, Func<UnidadeDaFase, ResourceContext> resource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        AnalisesDaFasePorUnidade? daFase = (await analises.PorUnidadeAsync(rota.ProcessoId, rota.FaseId, cancellationToken).ConfigureAwait(false))?.SoAsQue(contam);
        if (daFase is not { Unidades.Count: > 0 }) return new(ResultadoDoAcesso.Negado, null, []);

        Dictionary<UnidadeDaFase, DecisaoDeAcesso> decisoes = await DecidirAsync(
            verificador, daFase.Unidades, permissao, resource, cancellationToken).ConfigureAwait(false);
        return new(Desfecho([.. decisoes.Values]), daFase.FaseChave,
            [.. daFase.Analises.Where(analise => decisoes[analise.Unidade] is DecisaoPermitida)]);
    }

    /// <summary>
    /// Decide e registra como na fase, sobre as análises de todas as fases: cada unidade é consultada e registrada uma só vez, ainda que
    /// cuide de bancas em várias fases. O processo sem versão vigente é negado sem consultar a permissão.
    /// </summary>
    /// <param name="verificador">Quem decide a permissão e registra o desfecho.</param>
    /// <param name="processoId">O processo pedido.</param>
    /// <param name="permissao">A permissão exigida em cada unidade.</param>
    /// <param name="resource">O que se acessa, na unidade dada.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<AnalisesAlcancadasNoProcesso> ExigirNoProcessoAsync(
        IVerificadorDeAcesso verificador, Guid processoId, PermissaoSelecao permissao,
        Func<UnidadeDaFase, ResourceContext> resource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(verificador);
        AnalisesDoProcessoPorUnidade? doProcesso = await analises.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (doProcesso is not { Unidades.Count: > 0 }) return new(ResultadoDoAcesso.Negado, null);

        Dictionary<UnidadeDaFase, DecisaoDeAcesso> decisoes = await DecidirAsync(
            verificador, doProcesso.Unidades, permissao, resource, cancellationToken).ConfigureAwait(false);
        HashSet<Guid> permitidas = [.. decisoes.Where(static item => item.Value is DecisaoPermitida).Select(static item => item.Key.UnidadeId)];
        return new(Desfecho([.. decisoes.Values]), doProcesso.SoDasUnidades(permitidas));
    }

    private static async Task<Dictionary<UnidadeDaFase, DecisaoDeAcesso>> DecidirAsync(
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
    private static ResultadoDoAcesso Desfecho(IReadOnlyList<DecisaoDeAcesso> decisoes) =>
        decisoes.Any(static decisao => decisao is DecisaoPermitida)
            ? ResultadoDoAcesso.Permitido
            : decisoes.Select(static decisao => decisao.Resultado)
                .FirstOrDefault(static resultado => resultado != ResultadoDoAcesso.Negado, ResultadoDoAcesso.Negado);
}
