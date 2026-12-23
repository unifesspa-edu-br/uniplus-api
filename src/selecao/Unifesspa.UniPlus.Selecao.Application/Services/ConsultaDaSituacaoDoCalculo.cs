namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;

/// <summary>
/// Diz se um item do edital tem cálculo da classificação e se ele ainda corresponde aos dados de agora. Não trava o processo: lê tudo no
/// mesmo instante, e a resposta vale para ele.
/// </summary>
public sealed class ConsultaDaSituacaoDoCalculo(ConfiguracaoVigenteDoProcesso configuracoes, SituacaoDoCalculoDoItem situacoes,
    ILeituraNoMesmoInstante leitura, TimeProvider relogio)
{
    internal Task<Result<SituacaoDaClassificacaoDoItemDto>> ObterAsync(ObterSituacaoDaClassificacaoQuery query, CancellationToken cancellationToken) =>
        leitura.LerAsync(async cancelamento =>
        {
            DateTimeOffset instante = relogio.GetUtcNow();
            Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(
                query.ProcessoSeletivoId, query.Item.VersaoConfiguracaoId, cancelamento).ConfigureAwait(false);
            if (lida.IsFailure) return Result<SituacaoDaClassificacaoDoItemDto>.Failure(lida.Error!);
            Result<SituacaoDecidida> decidida = await situacoes.SituarAsync(
                new(query.ProcessoSeletivoId, query.Item.ProdutoId, lida.Value!, instante), null, cancelamento).ConfigureAwait(false);
            return decidida.IsSuccess
                ? Result<SituacaoDaClassificacaoDoItemDto>.Success(Montar(decidida.Value!, instante))
                : Result<SituacaoDaClassificacaoDoItemDto>.Failure(decidida.Error!);
        }, cancellationToken);

    private static SituacaoDaClassificacaoDoItemDto Montar(SituacaoDecidida decidida, DateTimeOffset instante) => new(
        CodigoComRotulo<SituacaoDaClassificacaoDoItem>.De(decidida.Situacao), decidida.CalculoId, decidida.Desatualizado,
        decidida.Motivo is { } motivo ? CodigoComRotulo<MotivoDaDesatualizacaoDoCalculo>.De(motivo) : null,
        decidida.Causas is null ? null : [.. decidida.Causas.Select(static causa => new CausaDoImpedimentoDoCalculoDto(causa.Code, causa.Message))],
        instante);
}
