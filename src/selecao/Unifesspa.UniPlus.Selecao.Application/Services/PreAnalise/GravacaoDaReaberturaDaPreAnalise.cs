namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Grava a reabertura já feita na avaliação, com o rascunho que ela traz de volta.</summary>
public sealed class GravacaoDaReaberturaDaPreAnalise(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IRascunhosDaConferenciaRepository rascunhos, IUnitOfWork unidade)
{
    private const string ConclusaoJaReaberta = "ux_reaberturas_da_pre_analise_conclusao";

    internal async Task<Result<ReaberturaDaPreAnalise>> GravarAsync(AvaliacaoDaConvocacao avaliacao, ReaberturaDaPreAnalise reabertura,
        ReaberturaPreparada preparada, CancellationToken cancellationToken)
    {
        avaliacoes.AdicionarReabertura(reabertura);
        rascunhos.Adicionar(RascunhoDaConferencia.Criar(preparada.RascunhoId, avaliacao, preparada.Rascunho, reabertura.ReabertaEm));
        return await SalvarAsync(reabertura, cancellationToken).ConfigureAwait(false);
    }

    // A rota tem chave de idempotência: o conflito vira recusa aqui, e o que não se salvou é descartado para a gravação
    // automática não o repetir (ADR-0119).
    private async Task<Result<ReaberturaDaPreAnalise>> SalvarAsync(
        ReaberturaDaPreAnalise reabertura, CancellationToken cancellationToken)
    {
        try
        {
            await unidade.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result<ReaberturaDaPreAnalise>.Success(reabertura);
        }
        catch (Exception excecao) when (AlteradoAoMesmoTempo(excecao))
        {
            unidade.DescartarAlteracoesNaoSalvas();
            return Result<ReaberturaDaPreAnalise>.Failure(AvaliacaoDaConvocacaoErrors.PrecondicaoFalhou());
        }
    }

    private static bool AlteradoAoMesmoTempo(Exception excecao) => OptimisticConcurrencyViolation.Is(excecao) ||
        ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao) is ConclusaoJaReaberta;
}
