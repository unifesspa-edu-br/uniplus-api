namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Grava o que a banca acrescentou ao julgamento. A trava do processo já põe os atos em fila; se ainda assim outro ato tiver
/// gravado antes, a chave única do banco recusa este, e a pessoa recebe o conflito para repetir.
/// </summary>
public sealed class GravacaoDoJulgamento(IJulgamentosDeRecurso julgamentos, IUnitOfWork unitOfWork)
{
    internal Task<Result> GravarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        GravarAsync(julgamento,
            static excecao => OptimisticConcurrencyViolation.Is(excecao) || OutroAtoGravouAntes(excecao), Conflito(), cancellationToken);

    /// <summary>Grava quem assumiu ou recebeu o recurso.</summary>
    /// <param name="julgamento">O julgamento com a atribuição incluída.</param>
    /// <param name="disputaPerdida">A resposta quando outra atribuição do mesmo recurso foi gravada antes.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    internal Task<Result> GravarAtribuicaoAsync(
        JulgamentoDeRecurso julgamento, DomainError disputaPerdida, CancellationToken cancellationToken) =>
        GravarAsync(julgamento, DisputaPeloCadastro.Perdida, disputaPerdida, cancellationToken);

    private async Task<Result> GravarAsync(JulgamentoDeRecurso julgamento, Func<Exception, bool> gravouAntes, DomainError recusa,
        CancellationToken cancellationToken)
    {
        await julgamentos.PrepararGravacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (gravouAntes(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(recusa);
        }
    }

    private static bool OutroAtoGravouAntes(Exception excecao) => ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao)
        is IJulgamentosDeRecurso.ChaveDoNumeroDaProposta or IJulgamentosDeRecurso.ChaveDoLugarDoVoto
            or IJulgamentosDeRecurso.ChaveDaVotacaoDaProposta or IJulgamentosDeRecurso.ChaveDaDevolucaoDaProposta
            or IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento;

    private static DomainError Conflito() =>
        new("uniplus.concorrencia.conflito", "O julgamento mudou antes de a operação ser registrada. Repita a operação.");
}
