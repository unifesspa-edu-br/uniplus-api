namespace Unifesspa.UniPlus.Selecao.Application.Services.PreAnalise;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class GravacaoDaReaberturaDaPreAnalise(
    IAvaliacoesDaConvocacaoRepository avaliacoes, IRascunhosDaConferenciaRepository rascunhos, IUnitOfWork unidade)
{
    private const string ConclusaoJaReaberta = "ux_reaberturas_da_pre_analise_conclusao";

    internal async Task<Result<ReaberturaDaPreAnalise>> GravarAsync(CadastroLiberado cadastro, ReaberturaPreparada preparada,
        DateTimeOffset instante, CancellationToken cancellationToken)
    {
        Result<ReaberturaDaPreAnalise> reaberta = cadastro.Avaliacao.Reabrir(cadastro.Designacao, preparada.Ultima, instante);
        if (reaberta.IsFailure)
        {
            return reaberta;
        }

        avaliacoes.AdicionarReabertura(reaberta.Value!);
        rascunhos.Adicionar(RascunhoDaConferencia.Criar(preparada.RascunhoId, cadastro.Avaliacao, preparada.Rascunho, instante));
        return await SalvarAsync(reaberta.Value!, cancellationToken).ConfigureAwait(false);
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
