namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class InativarModeloDeDocumentoCommandHandler
{
    public static async Task<Result> Handle(InativarModeloDeDocumentoCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result.Failure(RecusasDoModeloDeDocumento.NaoEncontrado);
        if (modelo.Situacao == SituacaoDoModeloDeDocumento.Inativo) return Result.Success();
        modelo.Inativar();
        return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
