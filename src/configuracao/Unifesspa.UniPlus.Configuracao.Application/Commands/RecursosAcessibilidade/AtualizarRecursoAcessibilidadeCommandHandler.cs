namespace Unifesspa.UniPlus.Configuracao.Application.Commands.RecursosAcessibilidade;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Atualiza o cadastro e reúne as recusas de campo e dos valores aceitos, preservando a unicidade na gravação.</summary>
public static class AtualizarRecursoAcessibilidadeCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarRecursoAcessibilidadeCommand command,
        IRecursoAcessibilidadeRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<(CodigoRecursoAcessibilidade Codigo, string Nome, string? Descricao)> campos =
            RecursoAcessibilidade.ValidarCamposEditaveis(command.Codigo, command.Nome, command.Descricao);
        RecursoAcessibilidade? recurso = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (recurso is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(campos.Errors, new DomainError(
                RecursoAcessibilidadeErrorCodes.NaoEncontrado, "Recurso de acessibilidade não encontrado."));
        }

        return await AtualizarExistenteAsync(command, recurso, campos.Errors, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        AtualizarRecursoAcessibilidadeCommand command, RecursoAcessibilidade recurso, IReadOnlyList<FieldError> campos,
        IRecursoAcessibilidadeRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        IReadOnlyList<FieldError> recusas = RecusasDoCadastro.Juntar(campos,
            await ConflitosDoRecursoDeAcessibilidade.ConsultarAsync(command.Codigo, command.Nome, campos, recurso, repository, cancellationToken).ConfigureAwait(false));
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        Result atualizar = recurso.Atualizar(command.Codigo, command.Nome, command.Descricao);
        return atualizar.IsFailure ? atualizar : await GravacaoDoCadastro.SalvarTraduzindoCorridaNoCampoAsync(
            unitOfWork, UniqueConstraintViolation.ConflitoDeUnicidade, cancellationToken).ConfigureAwait(false);
    }

}
