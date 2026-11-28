namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// No congelamento, o dado que um critério de desempate cita continua coletado, derivado ou calculado pelo
/// processo, no mesmo conjunto de referência dos gatilhos de exigência. Recebe o catálogo inteiro, da mesma leitura
/// única do congelamento. A gravação do desempate não faz esta conferência: o processo ainda pode passar a coletar
/// o dado até a publicação.
/// </summary>
internal static class ConferenciaDoDadoDoDesempate
{
    /// <summary>Uma recusa por critério que cita dado fora do processo, cada uma no campo do dado desse critério, na ordem dos critérios.</summary>
    public static IReadOnlyList<FieldError> Conferir(ProcessoSeletivo processo, IReadOnlyDictionary<string, FatoCandidatoView> catalogo)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);

        CriterioDesempate[] criterios = [.. processo.CriteriosDesempate.OrderBy(static c => c.Ordem)];

        return criterios.Any(static c => c.Parametros is ParametrosDesempatePredicadoFato)
            ? RecusasDosCriterios(criterios, VocabularioDeFatos.QueOProcessoResolve(processo, catalogo.Values))
            : [];
    }

    private static FieldError[] RecusasDosCriterios(CriterioDesempate[] criterios, HashSet<string> noProcesso) =>
        [.. criterios.Select((criterio, indice) => RecusaDoCriterio(criterio, indice, noProcesso)).OfType<FieldError>()];

    private static FieldError? RecusaDoCriterio(CriterioDesempate criterio, int indice, HashSet<string> noProcesso) =>
        criterio.Parametros is ParametrosDesempatePredicadoFato { Condicao.Fato: var dado } && !noProcesso.Contains(dado)
            ? new FieldError(
                $"classificacao.criterios[{indice}].parametros.{CondicaoDnf.CampoFato}",
                new DomainError(
                    DocumentoExigidoErrorCodes.FatoNaoColetadoPeloProcesso,
                    $"O dado '{dado}', citado pelo critério de desempate {criterio.Ordem}, não é coletado nem derivado pelo processo."))
            : null;
}
