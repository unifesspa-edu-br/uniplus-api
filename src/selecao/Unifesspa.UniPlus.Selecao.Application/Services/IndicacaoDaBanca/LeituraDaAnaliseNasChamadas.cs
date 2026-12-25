namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Uma chamada cuja versão do edital tem a análise pedida, e a análise como essa versão a declara.</summary>
internal sealed record AnaliseNaChamada(ChamadaPublicadaView Chamada, ConfiguracaoVigente Versao, AnaliseNoLugar Analise)
{
    internal int NumeroDaVersao => Versao.NumeroDaVersao;
}

/// <summary>
/// Reúne as chamadas da fase e a análise em cada uma. Cada versão do edital é lida uma só vez; a chamada cuja versão não tem a análise
/// fica de fora, sem recusa.
/// </summary>
public sealed class LeituraDaAnaliseNasChamadas(IChamadasPublicadasReader chamadas, LeituraDasAnalisesDaChamada analises)
{
    /// <param name="fase">A fase, com as análises que quem pede alcança.</param>
    /// <param name="analiseId">A análise pedida.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal async Task<Result<IReadOnlyList<AnaliseNaChamada>>> LerAsync(
        FaseNaIndicacao fase, Guid analiseId, CancellationToken cancellationToken)
    {
        ChamadaPublicadaView[] daFase = [.. (await chamadas.DoProcessoAsync(fase.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false))
            .Where(fase.Contem)];
        List<AnaliseNaChamada> comAAnalise = [];
        foreach (IGrouping<Guid, ChamadaPublicadaView> daVersao in daFase.GroupBy(static chamada => chamada.VersaoConfiguracaoId))
        {
            Result<AnalisesDaChamada> lidas = await analises.LerAsync(fase, daVersao.Key, cancellationToken).ConfigureAwait(false);
            if (lidas.IsFailure) return Result<IReadOnlyList<AnaliseNaChamada>>.Failure(lidas.Error!);
            if (lidas.Value!.Com(analiseId) is not { } analise) continue;
            comAAnalise.AddRange(daVersao.Select(chamada => new AnaliseNaChamada(chamada, lidas.Value.Versao, analise)));
        }

        return Result<IReadOnlyList<AnaliseNaChamada>>.Success(comAAnalise);
    }
}
