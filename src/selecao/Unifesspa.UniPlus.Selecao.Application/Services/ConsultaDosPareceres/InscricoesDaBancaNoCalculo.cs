namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.DecisaoDaHomologacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// As inscrições de um cálculo que a banca alcança, com a mesma seleção do registro do parecer: as outras não aparecem na lista nem nos
/// totais.
/// </summary>
internal sealed class InscricoesDaBancaNoCalculo(
    ILeitorDasInscricoesNoCalculo inscricoes, DisponibilidadeDasInscricoes disponibilidade, IPareceresDaClassificacaoRepository pareceres)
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
        Dictionary<Guid, InscricaoComCausas> noCalculo = (await inscricoes.ListarAsync(calculo.Id, inscricaoId, ct).ConfigureAwait(false))
            .ToDictionary(static lida => lida.Inscricao.InscricaoId);
        InscricoesDisponiveis alcancadas = await disponibilidade
            .SelecionarAsync(calculo.ProcessoSeletivoId, versao, ato, [.. noCalculo.Keys], ct).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, InscricaoNoCalculo> avaliadas = await pareceres.ListarAvaliadasAsync(
            calculo.OcorrenciaDoItem(), inscricaoId, ct).ConfigureAwait(false);
        return [.. alcancadas.Disponiveis
            .Select(alcancada => Linha(alcancada.Resumo, noCalculo[alcancada.Resumo.Id], avaliadas.GetValueOrDefault(alcancada.Resumo.Id)))
            .OrderBy(static linha => linha.NumeroDaInscricao, StringComparer.Ordinal).ThenBy(static linha => linha.InscricaoId)];
    }

    private static LinhaDoParecer Linha(ResumoDaInscricaoDoProcesso resumo, InscricaoComCausas lida, InscricaoNoCalculo? avaliada) =>
        new(resumo.Id, resumo.NumeroInscricao, lida.Inscricao.Sentido, lida.Causas, avaliada switch
        {
            null => null,
            _ when PareceresQueValem.Vale(avaliada, lida.Inscricao) => SituacaoDoParecerNoCalculo.Vale,
            _ => SituacaoDoParecerNoCalculo.DeixouDeValer,
        });
}
