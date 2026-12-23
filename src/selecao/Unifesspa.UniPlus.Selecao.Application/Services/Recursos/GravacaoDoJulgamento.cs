namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Grava o que a banca acrescentou ao julgamento. A trava do processo já põe os atos em fila; se ainda assim outro ato tiver
/// gravado antes, a chave única do banco recusa este, e a pessoa recebe o conflito para repetir.
/// </summary>
public sealed class GravacaoDoJulgamento(IJulgamentosDeRecurso julgamentos, IUnitOfWork unitOfWork)
{
    internal async Task<Result> GravarAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        await julgamentos.PrepararGravacaoAsync(julgamento, cancellationToken).ConfigureAwait(false);
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (OptimisticConcurrencyViolation.Is(excecao) || OutroAtoGravouAntes(excecao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(Conflito());
        }
    }

    private static bool OutroAtoGravouAntes(Exception excecao) => ConstraintVioladaNaGravacao.NomeDaConstraintDeUnicidadeViolada(excecao)
        is IJulgamentosDeRecurso.ChaveDoNumeroDaProposta or IJulgamentosDeRecurso.ChaveDoLugarDoVoto
            or IJulgamentosDeRecurso.ChaveDaVotacaoDaProposta or IJulgamentosDeRecurso.ChaveDaDevolucaoDaProposta
            or IJulgamentosDeRecurso.ChaveDaDecisaoDoJulgamento;

    private static DomainError Conflito() =>
        new("uniplus.concorrencia.conflito", "O julgamento mudou antes de a operação ser registrada. Repita a operação.");
}
