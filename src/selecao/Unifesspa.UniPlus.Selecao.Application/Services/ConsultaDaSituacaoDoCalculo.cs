namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Diz se um item do edital tem cálculo da classificação e se ele ainda corresponde aos dados de agora. Não trava o processo: lê tudo no
/// mesmo instante, e a resposta vale para ele.
/// </summary>
public sealed class ConsultaDaSituacaoDoCalculo(ConfiguracaoVigenteDoProcesso configuracoes, LeituraDaOcorrenciaDoItem ocorrencias,
    ILeitorDoUltimoCalculoDaClassificacao ultimos, ConferenciaDoCalculoDaClassificacao conferencia, ComparacaoDoCalculoComOsDadosAtuais comparacao,
    ILeituraNoMesmoInstante leitura, TimeProvider relogio)
{
    internal Task<Result<SituacaoDaClassificacaoDoItemDto>> ObterAsync(ObterSituacaoDaClassificacaoQuery query, CancellationToken cancellationToken) =>
        leitura.LerAsync(async cancelamento =>
        {
            DateTimeOffset instante = relogio.GetUtcNow();
            Result<ConfiguracaoVigente> lida = await configuracoes.LerDaVersaoAsync(
                query.ProcessoSeletivoId, query.Item.VersaoConfiguracaoId, cancelamento).ConfigureAwait(false);
            if (lida.IsFailure) return Result<SituacaoDaClassificacaoDoItemDto>.Failure(lida.Error!);
            Result<OcorrenciaDoItemDoEdital> item = await ocorrencias.LerAsync(
                query.ProcessoSeletivoId, query.Item.ProdutoId, lida.Value!, cancelamento).ConfigureAwait(false);
            if (item.IsFailure) return Result<SituacaoDaClassificacaoDoItemDto>.Failure(item.Error!);
            UltimoCalculoDaClassificacao? ultimo = await ultimos.LerAsync(item.Value!, cancelamento).ConfigureAwait(false);
            return ultimo is null
                ? await SemCalculoAsync(query, lida.Value!, instante, cancelamento).ConfigureAwait(false)
                : await ComCalculoAsync(query, lida.Value!, ultimo, instante, cancelamento).ConfigureAwait(false);
        }, cancellationToken);

    private async Task<Result<SituacaoDaClassificacaoDoItemDto>> SemCalculoAsync(
        ObterSituacaoDaClassificacaoQuery query, ConfiguracaoVigente vigente, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CalculoConferido> conferido = await conferencia.ConferirAsync(
            query.ProcessoSeletivoId, query.Item.ProdutoId, vigente, instante, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<SituacaoDaClassificacaoDoItemDto>.Failure(conferido.Error!);
        CausaDoImpedimentoDoCalculoDto[] causas = Causas(conferido.Value!.Impedimentos(vigente.Configuracao.Vagas));
        SituacaoDaClassificacaoDoItem situacao = causas.Length > 0 ? SituacaoDaClassificacaoDoItem.CalculoImpedido : SituacaoDaClassificacaoDoItem.NaoCalculada;
        return Result<SituacaoDaClassificacaoDoItemDto>.Success(
            new(CodigoComRotulo<SituacaoDaClassificacaoDoItem>.De(situacao), null, null, null, causas, instante));
    }

    private async Task<Result<SituacaoDaClassificacaoDoItemDto>> ComCalculoAsync(ObterSituacaoDaClassificacaoQuery query, ConfiguracaoVigente vigente,
        UltimoCalculoDaClassificacao ultimo, DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<CalculoComparado> comparado = await comparacao.CompararAsync(
            query.ProcessoSeletivoId, query.Item.ProdutoId, vigente, ultimo, instante, cancellationToken).ConfigureAwait(false);
        if (comparado.IsFailure) return Result<SituacaoDaClassificacaoDoItemDto>.Failure(comparado.Error!);
        (MotivoDaDesatualizacaoDoCalculo? motivo, IReadOnlyList<DomainError>? causas) = comparado.Value!;
        return Result<SituacaoDaClassificacaoDoItemDto>.Success(new(
            CodigoComRotulo<SituacaoDaClassificacaoDoItem>.De(Situacao(ultimo.Situacao)), ultimo.Id, motivo is not null,
            motivo is { } codigo ? CodigoComRotulo<MotivoDaDesatualizacaoDoCalculo>.De(codigo) : null, causas is null ? null : Causas(causas), instante));
    }

    internal static SituacaoDaClassificacaoDoItem Situacao(SituacaoDoCalculo calculo) => calculo switch
    {
        SituacaoDoCalculo.Concluido => SituacaoDaClassificacaoDoItem.Calculada,
        SituacaoDoCalculo.InterrompidoPorEmpate => SituacaoDaClassificacaoDoItem.InterrompidaPorEmpate,
        _ => throw new ArgumentOutOfRangeException(nameof(calculo), calculo, "Situação do cálculo sem correspondente."),
    };

    private static CausaDoImpedimentoDoCalculoDto[] Causas(IReadOnlyList<DomainError> causas) =>
        [.. causas.Select(static causa => new CausaDoImpedimentoDoCalculoDto(causa.Code, causa.Message))];
}
