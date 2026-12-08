namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Cursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarCursoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarCursoCommand command,
        ICursoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<(string Codigo, string Nome, string Grau, string NivelEnsino, GrupoCurso? GrupoAreaEnem)> campos =
            Curso.ValidarCamposEditaveis(command.Codigo, command.Nome, command.Grau, command.NivelEnsino, command.GrupoAreaEnem);
        Curso? curso = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (curso is null)
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, new DomainError(CursoErrorCodes.NaoEncontrado, "Curso não encontrado."));

        return await AtualizarExistenteAsync(command, curso, campos.Errors, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(AtualizarCursoCommand command, Curso curso, IReadOnlyList<FieldError> campos,
        ICursoRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        List<FieldError> recusas = [.. campos];
        if (!recusas.Any(erro => erro.Field == "codigo") && !string.Equals(command.Codigo, curso.Codigo, StringComparison.Ordinal)
            && await repository.CodigoExisteEntreVivosAsync(command.Codigo!, command.Id, cancellationToken).ConfigureAwait(false))
            recusas.Add(new FieldError("codigo", CodigoJaExisteErro()));
        return recusas.Count > 0 ? Result.ValidationFailure(recusas)
            : await AplicarAsync(curso, command, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AplicarAsync(Curso curso, AtualizarCursoCommand comando,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result resultado = curso.Atualizar(comando.Codigo, comando.Nome, comando.Grau, comando.NivelEnsino, comando.GrupoAreaEnem);
        return resultado.IsFailure ? resultado : await ConfirmarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> ConfirmarAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception excecao) when (UniqueConstraintViolation.GetViolatedConstraint(excecao) is { } restricao
            && UniqueConstraintViolation.IsCodigoConflict(restricao))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.ValidationFailure([new FieldError("codigo", CodigoJaExisteErro())]);
        }
    }

    private static DomainError CodigoJaExisteErro() =>
        new(CursoErrorCodes.CodigoJaExiste,
            "Já existe um curso vivo com o código informado.");
}
