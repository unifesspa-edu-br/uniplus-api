namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Lê as análises da fase na versão do edital que a chamada fixou, nunca na vigente, e entrega só as que quem pede alcança. A análise
/// de outra unidade fica de fora, como a que não existe.
/// </summary>
public sealed class LeituraDasAnalisesDaChamada(ConfiguracaoVigenteDoProcesso configuracoes)
{
    internal static bool Alcanca(FaseNaIndicacao fase, Guid analiseId) => fase.UnidadesDasAnalises.ContainsKey(analiseId);

    /// <param name="fase">A fase, com as análises que quem pede alcança.</param>
    /// <param name="versaoConfiguracaoId">A versão do edital que a chamada fixou.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<Result<AnalisesDaChamada>> LerAsync(
        FaseNaIndicacao fase, Guid versaoConfiguracaoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(
            fase.ProcessoSeletivoId, versaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (lida.IsFailure) return Result<AnalisesDaChamada>.Failure(lida.Error!);

        AnalisesDaChamada todas = AnalisesDaChamada.Na(lida.Value!, fase.FaseChave);
        return Result<AnalisesDaChamada>.Success(todas with { Analises = [.. todas.Analises.Where(analise => Alcanca(fase, analise.Id))] });
    }
}
