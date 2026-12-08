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
        DeclaracaoDoModeloDeDocumento declaracao = new(command.Nome, command.Descricao, command.TipoDeDocumentoId);
        List<FieldError> recusas = [.. declaracao.Recusas()];
        if (!recusas.Any(r => r.Field == "tipoDeDocumentoId") &&
            !await repository.TipoDeDocumentoExisteAsync(declaracao.TipoDeDocumentoId!.Value, cancellationToken).ConfigureAwait(false))
            recusas.Add(new("tipoDeDocumentoId", RecusasDoModeloDeDocumento.TipoInexistente));
        ModeloDeDocumento? modelo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        return await ConcluirAsync(modelo, declaracao, recusas, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ConcluirAsync(ModeloDeDocumento? modelo, DeclaracaoDoModeloDeDocumento declaracao,
        List<FieldError> recusas, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (modelo is null) return RecusasDoCadastro.RegistroNaoEncontrado(recusas, RecusasDoModeloDeDocumento.NaoEncontrado);
        if (modelo.RecusaDaAlteracaoDoTipo(declaracao) is { } recusa) recusas.Add(recusa);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        Result resultado = modelo.Alterar(declaracao);
        if (resultado.IsFailure) return resultado;
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success();
    }
}
