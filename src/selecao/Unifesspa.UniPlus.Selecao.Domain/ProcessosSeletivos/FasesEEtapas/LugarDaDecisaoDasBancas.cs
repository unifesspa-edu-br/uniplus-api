namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Onde um tipo de decisão das bancas é tomado, entre as decisões que um recurso do edital alcança, e que bancas o avaliam ali.</summary>
public sealed record LugarDaDecisaoDasBancas(LugarDaDecisao Lugar, IReadOnlySet<Guid> Bancas)
{
    /// <summary>Nulo quando o procedimento do tipo cita um item de avaliação, ou quando a decisão não se toma num lugar só.</summary>
    public static LugarDaDecisaoDasBancas? Do(
        ConfiguracaoPublicada configuracao, RecursoContraOResultado recurso, TipoMotivoDeDecisao tipoDeDecisao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(recurso);
        QuemJulgaORecurso.ItemJulgado[] doTipo = [.. Itens(configuracao).Where(item => EhDoTipo(item, recurso.Lugar, tipoDeDecisao))];
        if (doTipo.Any(static item => item.Procedimento!.Alvo is not null))
        {
            return null;
        }

        return doTipo.Select(Onde).Distinct().ToArray() is [var lugar]
            ? new(lugar, doTipo.SelectMany(static item => item.Avaliadoras).Select(static banca => banca.Id).ToHashSet())
            : null;
    }

    private static IReadOnlyList<QuemJulgaORecurso.ItemJulgado> Itens(ConfiguracaoPublicada configuracao) => QuemJulgaORecurso.Itens(
        CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases), EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas));

    private static bool EhDoTipo(QuemJulgaORecurso.ItemJulgado item, LugarDaDecisao doRecurso, TipoMotivoDeDecisao tipoDeDecisao) =>
        item.Procedimento?.TipoDeDecisao == tipoDeDecisao && DoRecurso(item.Recurso) == doRecurso;

    private static LugarDaDecisao Onde(QuemJulgaORecurso.ItemJulgado item) =>
        item.Decisao.EtapaQueDecidiu is { } etapa ? LugarDaDecisao.DaEtapa(etapa.Etapa.Id) : DoRecurso(item.Recurso);

    private static LugarDaDecisao DoRecurso(IRecursoNoLugar recurso) =>
        recurso is RecursoNaFase daFase ? LugarDaDecisao.DaFase(daFase.Fase.OrigemId) : LugarDaDecisao.DaEtapa(recurso.Etapa!.Etapa.Id);
}
