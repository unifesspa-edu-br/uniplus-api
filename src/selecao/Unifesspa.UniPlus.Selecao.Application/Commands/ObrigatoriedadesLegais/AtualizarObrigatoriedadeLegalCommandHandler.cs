namespace Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Handler convention-based do <see cref="AtualizarObrigatoriedadeLegalCommand"/>. Semântica full-replace
/// (ADR-0058 Emenda 1): o caller repassa todos os campos. Confere os campos antes de buscar a regra, e só muda
/// a regra rastreada depois de todas as recusas, para que uma recusa não deixe estado alterado no contexto.
/// </summary>
public static class AtualizarObrigatoriedadeLegalCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarObrigatoriedadeLegalCommand command, IObrigatoriedadeLegalRepository repository,
        ConferenciaDaObrigatoriedadeLegal conferencia, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(conferencia);
        List<FieldError> recusas = [.. await conferencia.ConferirAsync(command, cancellationToken).ConfigureAwait(false)];
        ObrigatoriedadeLegal? regra = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        if (regra is null)
        {
            return Result.ValidationFailure([.. recusas, new FieldError(null, RecusasDaObrigatoriedadeLegal.NaoEncontrada())]);
        }

        FieldError? repetida = await GravacaoDaObrigatoriedadeLegal.ConferirUnicidadeAsync(
            repository, recusas, command.RegraCodigo, command.Id, cancellationToken).ConfigureAwait(false);
        if (repetida is not null) recusas.Add(repetida);
        return recusas.Count > 0 ? Result.ValidationFailure(recusas)
            : await AtualizarEGravarAsync(command, regra, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarEGravarAsync(
        AtualizarObrigatoriedadeLegalCommand command, ObrigatoriedadeLegal regra,
        IObrigatoriedadeLegalRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Aplicar(command, regra);
        repository.Atualizar(regra);
        return await GravacaoDaObrigatoriedadeLegal.SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Os campos já passaram pela conferência do domínio, então a atualização não falha.
    private static void Aplicar(
        AtualizarObrigatoriedadeLegalCommand command,
        ObrigatoriedadeLegal regra) =>
        regra.Atualizar(
            command.TipoProcessoCodigo,
            CodigoLidoDoPedido.Ler<CategoriaObrigatoriedade>(command.Categoria),
            command.RegraCodigo,
            command.Predicado,
            command.ComoTextoNormativo(),
            command.VigenciaInicio,
            command.VigenciaFim);
}
