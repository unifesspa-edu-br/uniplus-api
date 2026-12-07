namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.Commands.TiposProcesso;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// A gravação do modelo, que a criação e a edição têm em comum: traduz as corridas de índice único
/// e de concorrência otimista (xmin) em recusa.
/// </summary>
internal static class GravacaoDoModelo
{
    private const string IndiceUnicoDoCodigo = "ux_modelos_formulario_codigo";

    /// <summary>Grava o modelo novo: o código é único entre todos os modelos, desativados inclusive.</summary>
    public static async Task<Result<Guid>> GravarNovoAsync(
        ModeloFormulario modelo, IModeloFormularioRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (await repository.CodigoExisteAsync(modelo.Codigo, cancellationToken).ConfigureAwait(false))
        {
            return Result<Guid>.Failure(CodigoJaExiste());
        }

        await repository.AdicionarAsync(modelo, cancellationToken).ConfigureAwait(false);
        DomainError? recusa = await GravacaoDoCadastro.SalvarOuDevolverRecusaAsync(
            unitOfWork, static exception => UniqueConstraintViolation.EhConflito(exception, IndiceUnicoDoCodigo)
                ? CodigoJaExiste() : null, cancellationToken).ConfigureAwait(false);
        return recusa is null ? Result<Guid>.Success(modelo.Id) : Result<Guid>.Failure(recusa);
    }

    /// <summary>Carrega o modelo, aplica a mutação e grava, traduzindo a corrida de concorrência em conflito.</summary>
    public static async Task<Result> MutarAsync(
        Guid id,
        Func<ModeloFormulario, Task<Result>> mutacao,
        IModeloFormularioRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ModeloFormulario? modelo = await repository.ObterPorIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (modelo is null)
        {
            return Result.Failure(new DomainError(ModeloFormularioErrorCodes.NaoEncontrado, "Modelo de formulário não encontrado."));
        }

        return await MutarEGravarAsync(modelo, mutacao, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> MutarEGravarAsync(
        ModeloFormulario modelo, Func<ModeloFormulario, Task<Result>> mutacao, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result resultado = await mutacao(modelo).ConfigureAwait(false);
        if (resultado.IsFailure)
        {
            // Sem descartar o que estiver pendente no modelo rastreado, o SaveChangesAsync do outbox
            // o gravaria mesmo com a recusa.
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return resultado;
        }

        DomainError? recusa = await GravacaoDoCadastro.SalvarOuDevolverRecusaAsync(
            unitOfWork, RecusaDeConcorrencia, cancellationToken).ConfigureAwait(false);
        return recusa is null ? Result.Success() : Result.Failure(recusa);
    }

    private static DomainError? RecusaDeConcorrencia(Exception exception) =>
        OptimisticConcurrencyViolation.Is(exception)
            ? new DomainError(ModeloFormularioErrorCodes.ConflitoDeConcorrencia,
                "Este modelo de formulário foi alterado concorrentemente. Tente novamente.") : null;

    private static DomainError CodigoJaExiste() => new(
        ModeloFormularioErrorCodes.CodigoJaExiste, "Já existe um modelo de formulário com o código informado.");
}
