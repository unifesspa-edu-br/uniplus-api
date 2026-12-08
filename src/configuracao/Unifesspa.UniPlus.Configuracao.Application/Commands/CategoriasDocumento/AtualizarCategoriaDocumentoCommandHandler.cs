namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CategoriasDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarCategoriaDocumentoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarCategoriaDocumentoCommand command,
        ICategoriaDocumentoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<(CodigoCategoriaDocumento Codigo, string Nome, string? Descricao, int Ordem)> campos =
            CategoriaDocumento.ValidarCamposEditaveis(command.Codigo, command.Nome, command.Descricao, command.Ordem);
        CategoriaDocumento? categoria = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (categoria is null)
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, new DomainError(
                CategoriaDocumentoErrorCodes.NaoEncontrada, "Categoria de documento não encontrada."));

        return await AtualizarExistenteAsync(command, categoria, campos.Errors, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(AtualizarCategoriaDocumentoCommand command, CategoriaDocumento categoria,
        IReadOnlyList<FieldError> campos, ICategoriaDocumentoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [.. campos];
        if (!recusas.Any(erro => erro.Field == "codigo")
            && !string.Equals(command.Codigo, categoria.Codigo.Valor, StringComparison.Ordinal)
            && await repository.CodigoExisteEntreVivosAsync(command.Codigo!, command.Id, cancellationToken).ConfigureAwait(false))
            recusas.Add(new FieldError("codigo", CodigoJaExisteErro()));
        if (recusas.Count > 0)
            return Result.ValidationFailure(recusas);
        Result atualizado = categoria.Atualizar(command.Codigo, command.Nome, command.Descricao, command.Ordem);
        return atualizado.IsFailure ? atualizado : await SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> SalvarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (UniqueConstraintViolation.GetViolatedConstraint(ex) is { } constraint
            && UniqueConstraintViolation.IsCodigoConflict(constraint))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([new FieldError("codigo", CodigoJaExisteErro())]);
        }

        return Result.Success();
    }

    private static DomainError CodigoJaExisteErro() =>
        new(CategoriaDocumentoErrorCodes.CodigoJaExiste,
            "Já existe uma categoria de documento viva com o código informado.");
}
