namespace Unifesspa.UniPlus.Configuracao.Application.Commands.DadosCandidato;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O fluxo comum das edições de um dado existente: carregar, aplicar a mutação do agregado e
/// gravar, traduzindo a corrida de concorrência otimista (xmin) em conflito.
/// </summary>
internal static class MutacaoDoDado
{
    private const string IndiceUnicoDoValor = RestricoesDoBanco.ValorDeDominioDoDadoCodigoUnico;

    public static Task<Result> AplicarAsync(
        Guid id,
        Func<DadoCandidato, Result> mutacao,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken) =>
        AplicarAsync(id, dado => Task.FromResult(mutacao(dado)), repository, unitOfWork, cancellationToken);

    /// <summary>A mutação assíncrona carrega o que precisa só depois de o dado existir.</summary>
    public static async Task<Result> AplicarAsync(
        Guid id,
        Func<DadoCandidato, Task<Result>> mutacao,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        DadoCandidato? dado = await repository.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (dado is null)
        {
            return Result.Failure(new DomainError(DadoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado."));
        }

        Result resultado = await mutacao(dado).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado;
        }

        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (UniqueConstraintViolation.EhConflito(ex, IndiceUnicoDoValor))
        {
            // Dois acréscimos simultâneos do mesmo código de valor que o token do dado não separou
            // (o interceptor o avança em toda mudança de valor, mas a linha nova pode chegar ao
            // índice único antes da checagem do token).
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                DadoValorDominioErrorCodes.CodigoDuplicado,
                "Já existe um valor de domínio com o código informado neste dado."));
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            // Os endpoints têm Idempotency-Key (ADR-0119): captura local e descarte, para o
            // SaveChangesAsync do outbox não reencontrar a entidade modificada.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(new DomainError(
                DadoCandidatoErrorCodes.ConflitoDeConcorrencia,
                "Este dado foi alterado concorrentemente. Tente novamente."));
        }

        return Result.Success();
    }
}
