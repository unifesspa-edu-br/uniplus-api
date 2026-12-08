namespace Unifesspa.UniPlus.Configuracao.Application.Commands.Modalidades;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Predicados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A regra de aplicabilidade como chega no comando e o catálogo contra o qual ela é conferida. A
/// regra ausente segue nula para o agregado recusar; a lista vazia é a regra incondicional.
/// </summary>
internal static class RegraDeAplicabilidadeDaEntrada
{
    private const string Campo = "regraDeAplicabilidade";

    public static PredicadoLido Montar(IReadOnlyList<IReadOnlyList<CondicaoDoPredicadoInput>>? entrada)
    {
        if (entrada is null)
        {
            return new(null, null, []);
        }

        PredicadoLido predicado = MontagemDoPredicado.Ler(entrada, new DomainError(
            ModalidadeErrorCodes.RegraDeAplicabilidadeMalformada, "Uma condição da regra de aplicabilidade veio nula."));
        return predicado with
        {
            Completo = predicado.Recusas.Count == 0 ? predicado.Completo ?? PredicadoDnf.SemClausula : null,
            Recusas = [.. predicado.Recusas.Select(static e => e.NoCaminhoDoItem(Campo))],
        };
    }

    /// <summary>
    /// A regra malformada segue nula para o agregado conferir os demais campos (ADR-0125), e ele a recusaria
    /// como ausente: as recusas da montagem entram no lugar da recusa de regra obrigatória, depois dos demais
    /// campos e antes das coerências.
    /// </summary>
    public static List<FieldError> ComAsRecusasDaMontagem(PredicadoLido montagem, IEnumerable<FieldError> recusasDoAgregado)
    {
        if (montagem.Recusas.Count == 0)
        {
            return [.. recusasDoAgregado];
        }

        return [.. recusasDoAgregado.SelectMany(recusa => recusa.Field == Campo ? montagem.Recusas : [recusa])
            .Distinct()];
    }

    public static async Task<CatalogoDeDados> CarregarCatalogoAsync(
        IDadoCandidatoRepository dadoRepository,
        IPrecedenciaFaseRepository precedenciaRepository,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<DadoCandidato> dados = await dadoRepository.ListarTodosAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<PrecedenciaFase> precedencias = await precedenciaRepository.ListarVivasAsync(cancellationToken).ConfigureAwait(false);
        return new CatalogoDeDados(dados, precedencias);
    }
}
