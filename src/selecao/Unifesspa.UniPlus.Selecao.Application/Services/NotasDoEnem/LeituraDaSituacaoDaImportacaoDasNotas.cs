namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

/// <summary>Tudo o que se leu das inscrições e da importação de uma etapa, no mesmo instante.</summary>
internal sealed record ImportacaoLida(CalculoConferido Conferido, UltimaConfirmacaoLida? Confirmacao,
    ResumoDaImportacaoDasNotasDto Resumo, SituacaoDecidida Calculo);

/// <summary>Lê as inscrições uma única vez e delas tira os impedimentos, o resumo e a situação do cálculo.</summary>
/// <remarks>Não autoriza e não trava: quem consulta chama no mesmo instante do banco.</remarks>
public sealed class LeituraDaSituacaoDaImportacaoDasNotas(ConferenciaDoCalculoDaClassificacao conferencia,
    LeituraDaConfirmacaoDaImportacaoDasNotas confirmacoes, LeituraDoResumoDaImportacaoDasNotas resumos, SituacaoDoCalculoDoItem situacoes)
{
    internal async Task<Result<ImportacaoLida>> LerAsync(Guid processoSeletivoId, Guid etapaProcessoId, ConfiguracaoVigente vigente,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Guid? primeiroResultado = PublicacaoDoResultadoDaClassificacao.ItemDoPrimeiroResultado(vigente.Configuracao);
        Result<CalculoConferido> conferido = await conferencia.ConferirAsync(
            processoSeletivoId, primeiroResultado, vigente, instante, cancellationToken).ConfigureAwait(false);
        if (conferido.IsFailure) return Result<ImportacaoLida>.Failure(conferido.Error!);
        Result<SituacaoDecidida> calculo = await situacoes.SituarAsync(
            new(processoSeletivoId, primeiroResultado, vigente, instante), conferido.Value, cancellationToken).ConfigureAwait(false);
        if (calculo.IsFailure) return Result<ImportacaoLida>.Failure(calculo.Error!);
        // Sem inscrição pelo sistema não há reabertura com que comparar a confirmação.
        DateTimeOffset fim = LeituraDaConfirmacaoDaImportacaoDasNotas.ExigidaEm(vigente)?.FimDasInscricoes ?? DateTimeOffset.MinValue;
        UltimaConfirmacaoLida? ultima = await confirmacoes.ObterUltimaAsync(
            processoSeletivoId, etapaProcessoId, fim, cancellationToken).ConfigureAwait(false);
        ResumoDaImportacaoDasNotasDto resumo = await resumos.LerAsync(
            processoSeletivoId, etapaProcessoId, vigente.Configuracao, conferido.Value!, cancellationToken).ConfigureAwait(false);
        return Result<ImportacaoLida>.Success(new(conferido.Value!, ultima, resumo, calculo.Value!));
    }
}
