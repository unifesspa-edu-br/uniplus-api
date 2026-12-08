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
    internal static readonly DomainError NaoEncontrado = new(DadoCandidatoErrorCodes.NaoEncontrado, "Dado do candidato não encontrado.");

    private const string IndiceUnicoDoValor = RestricoesDoBanco.ValorDeDominioDoDadoCodigoUnico;

    public static Task<Result> AplicarAsync(
        Guid id,
        IReadOnlyList<FieldError> recusasDoPedido,
        Func<DadoCandidato, Result> mutacao,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken) =>
        AplicarAsync(id, recusasDoPedido, dado => Task.FromResult(mutacao(dado)), repository, unitOfWork, cancellationToken);

    /// <summary>A mutação assíncrona carrega o que precisa só depois de o dado existir.</summary>
    public static async Task<Result> AplicarAsync(
        Guid id,
        IReadOnlyList<FieldError> recusasDoPedido,
        Func<DadoCandidato, Task<Result>> mutacao,
        IDadoCandidatoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        DadoCandidato? dado = await repository.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (dado is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(recusasDoPedido, NaoEncontrado);
        }

        Result resultado = await mutacao(dado).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            return resultado;
        }

        return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (UniqueConstraintViolation.EhConflito(ex, IndiceUnicoDoValor))
        {
            return RecusarGravacao(unitOfWork, new FieldError("codigo", new DomainError(DadoValorDominioErrorCodes.CodigoDuplicado,
                "Já existe um valor de domínio com o código informado neste dado.")));
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex))
        {
            return RecusarGravacao(unitOfWork, new FieldError(null, new DomainError(DadoCandidatoErrorCodes.ConflitoDeConcorrencia, "Este dado foi alterado concorrentemente. Tente novamente.")));
        }
    }

    private static Result RecusarGravacao(IUnitOfWork unitOfWork, FieldError recusa)
    {
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result.ValidationFailure([recusa]);
    }
}
