namespace Unifesspa.UniPlus.Selecao.Application.Commands.ObrigatoriedadesLegais;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Handler convention-based do <see cref="CriarObrigatoriedadeLegalCommand"/>. Confere os campos, depois as
/// referências e a unicidade do código, e só então cria a regra com o predicado recebido. A regra é
/// cross-cutting por tipo de processo — sem proprietário nem áreas de interesse.
/// </summary>
public static class CriarObrigatoriedadeLegalCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarObrigatoriedadeLegalCommand command, IObrigatoriedadeLegalRepository repository,
        ConferenciaDaObrigatoriedadeLegal conferencia, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(conferencia);
        List<FieldError> recusas = [.. await conferencia.ConferirAsync(command, cancellationToken).ConfigureAwait(false)];
        FieldError? repetida = await GravacaoDaObrigatoriedadeLegal.ConferirUnicidadeAsync(
            repository, recusas, command.RegraCodigo, null, cancellationToken).ConfigureAwait(false);
        if (repetida is not null) recusas.Add(repetida);
        return recusas.Count > 0 ? Result<Guid>.ValidationFailure(recusas)
            : await CriarEGravarAsync(command, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> CriarEGravarAsync(
        CriarObrigatoriedadeLegalCommand command, IObrigatoriedadeLegalRepository repository,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ObrigatoriedadeLegal regra = NovaRegra(command);
        await repository.AdicionarAsync(regra, cancellationToken).ConfigureAwait(false);
        Result gravado = await GravacaoDaObrigatoriedadeLegal.SalvarAsync(unitOfWork, cancellationToken).ConfigureAwait(false);
        return gravado.IsFailure ? Result<Guid>.ValidationFailure(gravado.Errors) : Result<Guid>.Success(regra.Id);
    }

    // Os campos já passaram pela conferência do domínio, então a criação não falha.
    private static ObrigatoriedadeLegal NovaRegra(CriarObrigatoriedadeLegalCommand command) =>
        ObrigatoriedadeLegal.Criar(
            command.TipoProcessoCodigo,
            CodigoLidoDoPedido.Ler<CategoriaObrigatoriedade>(command.Categoria),
            command.RegraCodigo,
            command.Predicado,
            command.ComoTextoNormativo(),
            command.VigenciaInicio,
            command.VigenciaFim).Value!;
}
