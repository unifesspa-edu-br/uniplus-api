namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class RetirarArquivoDoModeloCommandHandler
{
    public static async Task<Result> Handle(RetirarArquivoDoModeloCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, TimeProvider clock, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.ModeloId, cancellationToken).ConfigureAwait(false);
        if (modelo is null) return Result.Failure(RecusasDoModeloDeDocumento.NaoEncontrado);
        ArquivoDoModeloDeDocumento? arquivo = modelo.Arquivos.FirstOrDefault(a => a.Id == command.ArquivoId && a.Situacao == SituacaoDoArquivoDoModelo.Confirmado);
        if (arquivo is null) return Result.Failure(RecusasDoModeloDeDocumento.ArquivoNaoEncontrado);
        Result resultado = modelo.Retirar(arquivo, clock);
        if (resultado.IsFailure) return resultado;
        return await GravarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> GravarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
