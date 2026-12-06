namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class AlterarModeloDeDocumentoCommandHandler
{
    public static async Task<Result> Handle(AlterarModeloDeDocumentoCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result.Failure(RecusasDoModeloDeDocumento.NaoEncontrado);
        Result resultado = modelo.Alterar(new(command.Nome, command.Descricao, command.TipoDeDocumentoId));
        if (resultado.IsFailure) return resultado;
        return await ConferirTipoEGravarAsync(modelo, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ConferirTipoEGravarAsync(ModeloDeDocumento modelo, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (await repository.TipoDeDocumentoExisteAsync(modelo.TipoDeDocumentoId, cancellationToken).ConfigureAwait(false))
            return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
        unitOfWork.DescartarAlteracoesNaoSalvas();
        return Result.Failure(RecusasDoModeloDeDocumento.TipoInexistente);
    }

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
