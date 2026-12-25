namespace Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDosPareceres;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.PareceresDaClassificacao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <param name="Parecer">Nulo quando a inscrição não tem parecer neste resultado.</param>
internal sealed record InscricaoComParecer(InscricaoComCausas NoCalculo, SituacaoDoParecerNoCalculo? Parecer);

/// <summary>Cada inscrição de um cálculo com a situação do parecer dela sobre ele.</summary>
/// <remarks>Não autoriza nem olha o alcance de banca nenhuma: quem chama decide as duas coisas.</remarks>
public sealed class PareceresDasInscricoesNoCalculo(ILeitorDasInscricoesNoCalculo inscricoes, IPareceresDaClassificacaoRepository pareceres)
{
    /// <param name="calculoId">O cálculo.</param>
    /// <param name="item">O processo, o item e o ciclo do cálculo.</param>
    /// <param name="inscricaoId">A única inscrição a ler; nulo lê todas.</param>
    /// <param name="cancellationToken">Interrompe a leitura.</param>
    internal async Task<IReadOnlyList<InscricaoComParecer>> ListarAsync(
        Guid calculoId, OcorrenciaDoItemDoEdital item, Guid? inscricaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<InscricaoComCausas> noCalculo = await inscricoes.ListarAsync(calculoId, inscricaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, InscricaoNoCalculo> avaliadas = await pareceres
            .ListarAvaliadasAsync(item, inscricaoId, cancellationToken).ConfigureAwait(false);
        return [.. noCalculo.Select(lida => new InscricaoComParecer(
            lida, Situacao(avaliadas.GetValueOrDefault(lida.Inscricao.InscricaoId), lida.Inscricao)))];
    }

    private static SituacaoDoParecerNoCalculo? Situacao(InscricaoNoCalculo? avaliada, InscricaoNoCalculo atual) => avaliada switch
    {
        null => null,
        _ when PareceresQueValem.Vale(avaliada, atual) => SituacaoDoParecerNoCalculo.Vale,
        _ => SituacaoDoParecerNoCalculo.DeixouDeValer,
    };
}
