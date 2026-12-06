namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Kernel.Results;

public static class CadastrarModeloDeDocumentoCommandHandler
{
    public static async Task<Result<Guid>> Handle(CadastrarModeloDeDocumentoCommand command, IModeloDeDocumentoRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<ModeloDeDocumento> resultado = ModeloDeDocumento.Cadastrar(new(command.Nome, command.Descricao, command.TipoDeDocumentoId));
        if (resultado.IsFailure) return Result<Guid>.ValidationFailure(resultado.Errors);
        ModeloDeDocumento modelo = resultado.Value!;
        if (!await repository.TipoDeDocumentoExisteAsync(modelo.TipoDeDocumentoId, cancellationToken).ConfigureAwait(false))
            return Result<Guid>.Failure(RecusasDoModeloDeDocumento.TipoInexistente);
        await repository.AdicionarAsync(modelo, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<Guid>.Success(modelo.Id);
    }
}
