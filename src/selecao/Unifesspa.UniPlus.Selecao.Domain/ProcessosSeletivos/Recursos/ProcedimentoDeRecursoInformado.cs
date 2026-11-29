namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O procedimento de recurso como chegou para conferência: cada dado aceito, ou nulo quando a leitura o recusou. A conferência
/// do lugar só julga o dado aceito, para que a recusa de um dado não esconda a dos outros nem crie uma recusa falsa.
/// </summary>
public sealed record ProcedimentoDeRecursoInformado
{
    private readonly bool _alvoRecusado;

    private ProcedimentoDeRecursoInformado(
        TipoMotivoDeDecisao? tipoDeDecisao, AlvoDoProcedimentoDeRecurso? alvo, bool alvoRecusado, ReferenciaRegra? regra)
    {
        TipoDeDecisao = tipoDeDecisao;
        Alvo = alvo;
        _alvoRecusado = alvoRecusado;
        Regra = regra;
    }

    /// <summary>O tipo de decisão, ou nulo quando foi recusado.</summary>
    public TipoMotivoDeDecisao? TipoDeDecisao { get; }

    /// <summary>O alvo, ou nulo quando o procedimento cobre o tipo inteiro ou quando o alvo foi recusado.</summary>
    public AlvoDoProcedimentoDeRecurso? Alvo { get; }

    /// <summary>A regra, ou nula quando foi recusada.</summary>
    public ReferenciaRegra? Regra { get; }

    /// <summary>A declaração, quando o tipo, o alvo e a regra foram aceitos; nula quando algum foi recusado.</summary>
    public ProcedimentoDeRecursoDeclarado? Declarado =>
        TipoDeDecisao is { } tipo && !_alvoRecusado && Regra is not null ? ProcedimentoDeRecursoDeclarado.De(tipo, Alvo, Regra) : null;

    /// <summary>Se o tipo e o alvo foram aceitos: só então se sabe que matéria o procedimento cobre.</summary>
    internal bool MateriaConhecida => TipoDeDecisao is not null && !_alvoRecusado;

    /// <summary>
    /// Se não se sabe se este procedimento cobre o tipo dado: a matéria é desconhecida e o tipo recusado pode ser qualquer um, ou o
    /// alvo recusado é deste tipo.
    /// </summary>
    internal bool CoberturaIndeterminadaDo(TipoMotivoDeDecisao tipo) => !MateriaConhecida && (TipoDeDecisao is null || TipoDeDecisao == tipo);

    public static ProcedimentoDeRecursoInformado De(TipoMotivoDeDecisao? tipoDeDecisao, AlvoDoProcedimentoDeRecurso? alvo, ReferenciaRegra? regra) =>
        new(tipoDeDecisao, alvo, alvoRecusado: false, regra);

    public static ProcedimentoDeRecursoInformado ComAlvoRecusado(TipoMotivoDeDecisao? tipoDeDecisao, ReferenciaRegra? regra) =>
        new(tipoDeDecisao, alvo: null, alvoRecusado: true, regra);

    public static ProcedimentoDeRecursoInformado Aceito(ProcedimentoDeRecursoDeclarado declarado)
    {
        ArgumentNullException.ThrowIfNull(declarado);

        return new(declarado.TipoDeDecisao, declarado.Alvo, alvoRecusado: false, declarado.Regra);
    }

    /// <summary>Se os dois cobrem a mesma matéria: o mesmo tipo de decisão e o mesmo alvo, qualquer que seja a regra.</summary>
    internal bool CobreAMesmaMateria(ProcedimentoDeRecursoInformado outro)
    {
        ArgumentNullException.ThrowIfNull(outro);
        return TipoDeDecisao == outro.TipoDeDecisao && Alvo == outro.Alvo;
    }
}
