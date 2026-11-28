namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A regra de aplicabilidade como chega no comando e o catálogo contra o qual ela é conferida. A
/// regra ausente segue nula para o agregado recusar; a lista vazia é a regra incondicional.
/// </summary>
internal static class RegraDeAplicabilidadeDaEntrada
{
    private const string Campo = "regraDeAplicabilidade";

    public static Result<PredicadoDnf?> Montar(IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>>? entrada)
    {
        if (entrada is null)
        {
            return Result<PredicadoDnf?>.Success(null);
        }

        Result<PredicadoDnf> predicado = MontagemDoPredicado.Montar(entrada, new DomainError(
            ModalidadeErrorCodes.RegraDeAplicabilidadeMalformada, "Uma condição da regra de aplicabilidade veio nula."));
        return predicado.IsSuccess
            ? Result<PredicadoDnf?>.Success(predicado.Value)
            : Result<PredicadoDnf?>.ValidationFailure([.. predicado.Errors.Select(static e => e.NoCaminhoDoItem(Campo))]);
    }

    /// <summary>
    /// A regra malformada segue nula para o agregado conferir os demais campos (ADR-0125), e ele a recusaria
    /// como ausente: as recusas da montagem entram no lugar da recusa de regra obrigatória, depois dos demais
    /// campos e antes das coerências.
    /// </summary>
    public static List<FieldError> ComAsRecusasDaMontagem(Result<PredicadoDnf?> montagem, IEnumerable<FieldError> recusasDoAgregado)
    {
        if (montagem.IsSuccess)
        {
            return [.. recusasDoAgregado];
        }

        return [.. recusasDoAgregado.SelectMany(recusa => recusa.Field == Campo ? montagem.Errors : [recusa])
            .Distinct()];
    }

    public static async Task<CatalogoDeFatos> CarregarCatalogoAsync(
        IFatoCandidatoRepository fatoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<FatoCandidato> fatos = await fatoRepository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrecedenciaFase> precedencias = await precedenciaRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);
        return new CatalogoDeFatos(fatos, precedencias);
    }
}
