namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O recurso que o edital prevê contra um resultado preliminar: a fase ou a etapa que o declara, os prazos e as condições dele e
/// como cada matéria é revisada.
/// </summary>
public sealed record RecursoContraOResultado(
    LugarDaDecisao Lugar, string NomeDoLugar, ParametrosRegraPrazoRecurso Parametros, ProcedimentosDeRecurso Procedimentos)
{
    /// <summary>Os tipos de decisão contra os quais cabe este recurso: a publicação exige um procedimento para cada um.</summary>
    public IReadOnlyList<TipoMotivoDeDecisao> TiposDeDecisao { get; } =
        [.. Procedimentos.Itens.Select(static procedimento => procedimento.TipoDeDecisao).Distinct()];

    /// <summary>
    /// O recurso da fase ou da etapa que aponta o item do edital; nulo quando nenhum o aponta. Cada resultado preliminar tem no
    /// máximo um recurso (UNI-REQ-0080).
    /// </summary>
    public static RecursoContraOResultado? Do(ConfiguracaoPublicada configuracao, Guid itemPublicadoId)
    {
        ArgumentNullException.ThrowIfNull(configuracao);

        return DasFases(configuracao, itemPublicadoId).Concat(DasEtapas(configuracao, itemPublicadoId)).SingleOrDefault();
    }

    private static IEnumerable<RecursoContraOResultado> DasFases(ConfiguracaoPublicada configuracao, Guid itemPublicadoId) =>
        configuracao.Cronograma.CronogramaFases
            .Where(fase => fase.RegraRecurso?.ProdutoAncoraId == itemPublicadoId)
            .Select(static fase => new RecursoContraOResultado(
                LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), fase.Citacao.Nome, fase.RegraRecurso!.Parametros, fase.RegraRecurso.Procedimentos));

    private static IEnumerable<RecursoContraOResultado> DasEtapas(ConfiguracaoPublicada configuracao, Guid itemPublicadoId) =>
        configuracao.Avaliacao.Etapas.SelectMany(etapa => etapa.Recursos
            .Where(recurso => recurso.ProdutoAncoraId == itemPublicadoId)
            .Select(recurso => new RecursoContraOResultado(
                LugarDaDecisao.DaEtapa(etapa.Id), etapa.Nome, recurso.Parametros, recurso.Procedimentos)));
}
