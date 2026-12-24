namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O desfecho do acesso à indicação numa fase; a fase só vem quando o acesso é permitido.</summary>
public sealed record AcessoAFaseNaIndicacao(ResultadoDoAcesso Resultado, FaseNaIndicacao? Fase);

/// <summary>O desfecho do acesso à indicação numa chamada; a chamada só vem quando o acesso é permitido.</summary>
public sealed record AcessoAChamadaNaIndicacao(ResultadoDoAcesso Resultado, ChamadaNaIndicacao? Chamada);

/// <summary>
/// Quem pode ver quem espera a indicação e indicar a banca: quem tem a permissão na unidade que cuida das bancas de alguma análise da
/// fase que recebe pessoas convocadas em chamada, e só nas análises dessas unidades. Cuidar só de análise de recurso não dá acesso. A
/// permissão é conferida antes de qualquer leitura de chamada, e a chamada de outra fase é negada como o processo inexistente.
/// </summary>
public static class AcessoAIndicacaoDeBanca
{
    public static async Task<AcessoAFaseNaIndicacao> DecidirNaFaseAsync(
        IVerificadorDeAcesso verificador, AcessoAsAnalisesDaFase analises, (Guid ProcessoId, Guid FaseId) rota,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(analises);
        AnalisesAlcancadas alcancadas = await analises.ExigirAsync(verificador, rota, static analise => analise.AceitaFormaDeEncaminhamento,
            PermissaoSelecao.BancasIndicar, unidade => AcessoAoProcesso.ResourceDaIndicacaoDeBanca(unidade, rota.ProcessoId),
            cancellationToken).ConfigureAwait(false);
        return alcancadas.Resultado != ResultadoDoAcesso.Permitido
            ? new(alcancadas.Resultado, null)
            : new(alcancadas.Resultado, new(rota.ProcessoId, rota.FaseId, alcancadas.FaseChave!,
                alcancadas.Analises.ToDictionary(static analise => analise.Analise.PrimeiraBancaId, static analise => analise.Unidade)));
    }

    public static async Task<AcessoAChamadaNaIndicacao> DecidirNaChamadaAsync(
        IVerificadorDeAcesso verificador, AcessoAsAnalisesDaFase analises, IChamadasPublicadasReader chamadas,
        (Guid ProcessoId, Guid FaseId, Guid ChamadaId) rota, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamadas);
        AcessoAFaseNaIndicacao naFase = await DecidirNaFaseAsync(
            verificador, analises, (rota.ProcessoId, rota.FaseId), cancellationToken).ConfigureAwait(false);
        if (naFase.Fase is not { } fase) return new(naFase.Resultado, null);

        ChamadaPublicadaView? daFase = (await chamadas.DoProcessoAsync(rota.ProcessoId, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(chamada => chamada.ChamadaId == rota.ChamadaId && fase.Contem(chamada));
        return daFase is null ? new(ResultadoDoAcesso.Negado, null) : new(naFase.Resultado, new(fase, daFase));
    }

    /// <summary>
    /// Um registro de acesso por inscrição mostrada, na unidade da análise, antes da resposta; a negativa ou a falha na gravação
    /// interrompe a consulta.
    /// </summary>
    internal static async Task<Result> RegistrarExibidasAsync(AcessoAsInscricoesExibidas exibidas, FaseNaIndicacao fase,
        Guid analiseId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        if (inscricaoIds.Count == 0) return Result.Success();
        Result<DecisaoPermitida> decisao = await DecidirNaAnaliseAsync(exibidas, fase, analiseId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result.Failure(decisao.Error!);
        await exibidas.RegistrarAsync(decisao.Value!, inscricaoIds, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    /// <summary>
    /// Registra o pedido na fase, antes de uma leitura que alcança pessoas que a resposta não mostra; a negativa ou a falha na
    /// gravação interrompe a consulta.
    /// </summary>
    internal static async Task<Result> RegistrarPedidoAsync(AcessoAsInscricoesExibidas exibidas, IVerificadorDeAcesso verificador,
        FaseNaIndicacao fase, Guid analiseId, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decisao = await DecidirNaAnaliseAsync(exibidas, fase, analiseId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsFailure) return Result.Failure(decisao.Error!);
        await verificador.RegistrarDesfechoAsync([decisao.Value!], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }

    private static Task<Result<DecisaoPermitida>> DecidirNaAnaliseAsync(
        AcessoAsInscricoesExibidas exibidas, FaseNaIndicacao fase, Guid analiseId, CancellationToken cancellationToken) =>
        exibidas.DecidirAsync(daClasse: null, PermissaoSelecao.BancasIndicar.Requisito,
            AcessoAoProcesso.ResourceDaIndicacaoDeBanca(fase.UnidadesDasAnalises[analiseId], fase.ProcessoSeletivoId), cancellationToken);
}
