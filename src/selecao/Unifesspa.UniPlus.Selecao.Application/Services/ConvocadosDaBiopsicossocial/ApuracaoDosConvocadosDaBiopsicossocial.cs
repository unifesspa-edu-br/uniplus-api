namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

/// <summary>
/// Reúne quem foi convocado numa chamada e passa por alguma avaliação biopsicossocial dela, tenha ou não concluído o envio. Quem não dá
/// para saber se passa, por faltar um dado na inscrição, fica de fora, e só a quantidade vai ao registro técnico.
/// </summary>
public sealed partial class ApuracaoDosConvocadosDaBiopsicossocial(
    ApuracaoDasConvocacoesDaAnalise apuracao, ILogger<ApuracaoDosConvocadosDaBiopsicossocial> logger)
{
    /// <returns>Uma linha por pessoa, na ordem das convocações.</returns>
    internal async Task<IReadOnlyList<ConvocacaoNaAnalise>> ApurarAsync(
        ChamadaDaBiopsicossocial chamada, string? modalidade, CancellationToken cancellationToken)
    {
        FiltroDasConvocacoesDaAnalise filtro = new() { Modalidade = modalidade };
        List<ConvocacaoNaAnalise> apuradas = [];
        foreach (AnaliseNaChamada analise in chamada.Analises)
            apuradas.AddRange(await apuracao.ApurarAsync([analise], filtro, cancellationToken).ConfigureAwait(false));

        ConvocacaoNaAnalise[] passam = [.. apuradas.Where(static linha => linha.Situacao != SituacaoNaAnalise.DadoAusenteNaInscricao)
            .DistinctBy(static linha => linha.IdDaLinha).OrderBy(static linha => linha.IdDaLinha)];
        int naoApuradas = apuradas.Select(static linha => linha.IdDaLinha).Except(passam.Select(static linha => linha.IdDaLinha)).Count();
        if (naoApuradas > 0) LogNaoApuradas(logger, chamada.Id, naoApuradas);
        return passam;
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Chamada {ChamadaId}: {Quantidade} convocações ficaram fora da relação da avaliação biopsicossocial por faltar dado na inscrição.")]
    private static partial void LogNaoApuradas(ILogger logger, Guid chamadaId, int quantidade);
}
