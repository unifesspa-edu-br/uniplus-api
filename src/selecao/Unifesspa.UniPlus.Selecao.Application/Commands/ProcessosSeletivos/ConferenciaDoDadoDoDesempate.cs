namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

using Domain.Entities;
using Domain.ProcessosSeletivos.FasesEEtapas;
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
    /// <summary>
    /// Uma recusa por critério que cita dado fora do processo, cada uma no campo do dado desse critério, na ordem dos critérios. O dado
    /// que o documento enviou numa parte que a leitura não adotou não é acusado: a causa é a da parte ou a da fase dela.
    /// </summary>
    public static IReadOnlyList<FieldError> Conferir(
        ProcessoSeletivo processo, IReadOnlyDictionary<string, DadoCandidatoView> catalogo, OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(catalogo);
        ArgumentNullException.ThrowIfNull(origem);

        CriterioDesempate[] criterios = [.. processo.CriteriosDesempate.OrderBy(static c => c.Ordem)];

        return criterios.Any(static c => c.Parametros is ParametrosDesempatePredicadoDado)
            ? RecusasDosCriterios(criterios, VocabularioDeDados.QueOProcessoResolve(processo, catalogo.Values, origem))
            : [];
    }

    private static FieldError[] RecusasDosCriterios(CriterioDesempate[] criterios, HashSet<string> noProcesso) =>
        [.. criterios.Select((criterio, indice) => RecusaDoCriterio(criterio, indice, noProcesso)).OfType<FieldError>()];

    private static FieldError? RecusaDoCriterio(CriterioDesempate criterio, int indice, HashSet<string> noProcesso) =>
        criterio.Parametros is ParametrosDesempatePredicadoDado { Condicao.Dado: var dado } && !noProcesso.Contains(dado)
            ? new FieldError(
                $"classificacao.criterios[{indice}].parametros.{CondicaoDnf.CampoDado}",
                new DomainError(
                    DocumentoExigidoErrorCodes.DadoNaoColetadoPeloProcesso,
                    $"O dado '{dado}', citado pelo critério de desempate {criterio.Ordem}, não é coletado nem derivado pelo processo."))
            : null;
}
