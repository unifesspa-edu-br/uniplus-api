namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que a pessoa contesta: a decisão de uma fase ou etapa, o tipo dela e, quando houver, a parte da matéria e a chamada. A
/// igualdade é pelo valor.
/// </summary>
public sealed record DecisaoContestada
{
    private DecisaoContestada(LugarDaDecisao lugar, TipoMotivoDeDecisao tipo, AlvoDoProcedimentoDeRecurso? alvo, Guid? chamadaId)
    {
        Lugar = lugar;
        TipoDeDecisao = tipo;
        Alvo = alvo;
        ChamadaId = chamadaId;
    }

    public LugarDaDecisao Lugar { get; }

    public TipoMotivoDeDecisao TipoDeDecisao { get; }

    /// <summary>O item de avaliação ou a área do ENEM; nulo quando o recurso é contra a decisão inteira.</summary>
    public AlvoDoProcedimentoDeRecurso? Alvo { get; }

    /// <summary>A chamada em que a decisão foi tomada; nula quando a decisão não é de uma chamada.</summary>
    public Guid? ChamadaId { get; }

    public static DecisaoContestada Criar(LugarDaDecisao lugar, TipoMotivoDeDecisao tipo, AlvoDoProcedimentoDeRecurso? alvo, Guid? chamadaId)
    {
        ArgumentNullException.ThrowIfNull(lugar);
        ArgumentOutOfRangeException.ThrowIfEqual(chamadaId, Guid.Empty);
        return Enum.IsDefined(tipo)
            ? new(lugar, tipo, alvo, chamadaId)
            : throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "O tipo de decisão não existe.");
    }

    /// <summary>Remonta a decisão a partir dos valores gravados, um por coluna.</summary>
    internal static DecisaoContestada Reidratar(Guid? tipoFaseOrigemId, Guid? etapaProcessoId, TipoMotivoDeDecisao tipo,
        TipoDeAlvoDoProcedimentoDeRecurso? tipoDoAlvo, string? alvo, Guid? chamadaId) =>
        Criar(
            etapaProcessoId is { } etapa ? LugarDaDecisao.DaEtapa(etapa) : LugarDaDecisao.DaFase(tipoFaseOrigemId!.Value),
            tipo, AlvoGravado(tipoDoAlvo, alvo), chamadaId);

    private static AlvoDoProcedimentoDeRecurso? AlvoGravado(TipoDeAlvoDoProcedimentoDeRecurso? tipo, string? valor) => tipo switch
    {
        null => null,
        TipoDeAlvoDoProcedimentoDeRecurso.ItemDeAvaliacao => AlvoDoProcedimentoDeRecurso.DoItem(Guid.Parse(valor!)),
        TipoDeAlvoDoProcedimentoDeRecurso.AreaDoEnem => AlvoDoProcedimentoDeRecurso.DaArea(valor!),
        _ => throw new InvalidOperationException($"O tipo de alvo {tipo}, gravado na decisão contestada, não existe."),
    };
}
