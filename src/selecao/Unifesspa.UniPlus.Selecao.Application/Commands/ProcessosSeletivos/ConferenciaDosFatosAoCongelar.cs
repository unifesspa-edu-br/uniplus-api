namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Abstractions;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;

internal static class ConferenciaDosFatosAoCongelar
{
    /// <summary>
    /// Reconfere os fatos contra o catálogo vivo e congela o metadado dos que as condições citam.
    /// O catálogo pode reclassificar a origem de um fato depois que ele virou fato coletado, e um
    /// vínculo morto congelado numa versão append-only seria irreparável. Os fatos dos gatilhos
    /// continuam no processo e conhecidos até a fase de cada exigência, e o dado de cada critério de desempate
    /// continua no processo, porque itens, formulários e derivações mudam depois que a exigência ou o critério
    /// os citou.
    /// </summary>
    /// <remarks>Pressupõe os fatos coletados coletáveis: quem chama confere a coletabilidade antes.</remarks>
    /// <returns>O metadado congelado dos fatos citados em condição.</returns>
    internal static Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?> Conferir(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo, FatosDasVersoesPublicadas? publicadas)
    {
        Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?> metadados =
            ResolvedorMetadadosFatosCongelados.Resolver(processo, catalogoPorCodigo);
        IReadOnlyList<FieldError> incoerencias = metadados.IsFailure ? [] : Incoerencias(processo, catalogoPorCodigo, publicadas);

        return incoerencias.Count == 0 ? metadados : Result<IReadOnlyDictionary<string, MetadadoFatoCongelado>?>.ValidationFailure(incoerencias);
    }

    // Os gatilhos, o desempate e o dado que decide o acréscimo não dependem uns dos outros: as recusas de todos saem juntas, nessa ordem.
    private static IReadOnlyList<FieldError> Incoerencias(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogoPorCodigo, FatosDasVersoesPublicadas? publicadas) =>
    [
        .. SemCampo(ConferenciaDosFatosDosGatilhos.Conferir(processo, catalogoPorCodigo, publicadas)),
        .. ConferenciaDoDadoDoDesempate.Conferir(processo, catalogoPorCodigo),
        .. SemCampo(ConferenciaDoFatoDeElegibilidade.Conferir(processo, catalogoPorCodigo)),
    ];

    private static FieldError[] SemCampo(DomainError? recusa) => recusa is null ? [] : [new FieldError(null, recusa)];
}
