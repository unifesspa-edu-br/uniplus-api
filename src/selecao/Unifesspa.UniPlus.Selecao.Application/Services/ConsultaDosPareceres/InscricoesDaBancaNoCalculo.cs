namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As inscrições de um cálculo que a banca alcança, com a mesma seleção do registro do parecer: as outras não aparecem na lista nem nos
/// totais.
/// </summary>
internal sealed class InscricoesDaBancaNoCalculo(PareceresDasInscricoesNoCalculo pareceres, DisponibilidadeDasInscricoes disponibilidade)
{
    /// <returns>Na ordem do número da inscrição.</returns>
    internal Task<IReadOnlyList<LinhaDoParecer>> ListarAsync(
        CalculoDaClassificacao calculo, AtoAutorizadoDaBanca ato, ConfiguracaoVigente versao, CancellationToken ct) =>
        LerAsync(calculo, ato, versao, null, ct);

    /// <returns>Nulo quando a inscrição não está no cálculo ou a banca não a alcança.</returns>
    internal async Task<LinhaDoParecer?> ObterAsync(
        CalculoDaClassificacao calculo, AtoAutorizadoDaBanca ato, ConfiguracaoVigente versao, Guid inscricaoId, CancellationToken ct) =>
        (await LerAsync(calculo, ato, versao, inscricaoId, ct).ConfigureAwait(false)).SingleOrDefault();

    private async Task<IReadOnlyList<LinhaDoParecer>> LerAsync(
        CalculoDaClassificacao calculo, AtoAutorizadoDaBanca ato, ConfiguracaoVigente versao, Guid? inscricaoId, CancellationToken ct)
    {
        Dictionary<Guid, InscricaoComParecer> noCalculo = (await pareceres
            .ListarAsync(calculo.Id, calculo.OcorrenciaDoItem(), inscricaoId, ct).ConfigureAwait(false))
            .ToDictionary(static lida => lida.NoCalculo.Inscricao.InscricaoId);
        InscricoesDisponiveis alcancadas = await disponibilidade
            .SelecionarAsync(calculo.ProcessoSeletivoId, versao, ato, [.. noCalculo.Keys], ct).ConfigureAwait(false);
        return [.. alcancadas.Disponiveis
            .Select(alcancada => Linha(alcancada.Resumo, noCalculo[alcancada.Resumo.Id]))
            .OrderBy(static linha => linha.NumeroDaInscricao, StringComparer.Ordinal).ThenBy(static linha => linha.InscricaoId)];
    }

    private static LinhaDoParecer Linha(ResumoDaInscricaoDoProcesso resumo, InscricaoComParecer lida) =>
        new(resumo.Id, resumo.NumeroInscricao, lida.NoCalculo.Inscricao.Sentido, lida.NoCalculo.Causas, lida.Parecer);
}
