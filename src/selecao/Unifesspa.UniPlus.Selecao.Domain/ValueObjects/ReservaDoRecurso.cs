namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A situação calculada da reserva de um recurso dentro da banca.</summary>
public sealed record ReservaDoRecurso
{
    private ReservaDoRecurso(SituacaoDaReservaDoRecurso situacao, DesignacaoNaBanca? designacao = null, bool porSubstituicao = false) =>
        (Situacao, Designacao, PorSubstituicao) = (situacao, designacao, porSubstituicao);

    public SituacaoDaReservaDoRecurso Situacao { get; }
    public DesignacaoNaBanca? Designacao { get; }
    public bool PorSubstituicao { get; }

    public static ReservaDoRecurso Calcular(CriterioDeAtribuicaoDoRecurso? criterio, bool resultadoDeChamada,
        Guid bancaId, ParecerDaDecisaoContestada parecer, LugaresDaBanca lugares)
    {
        ArgumentNullException.ThrowIfNull(parecer);
        ArgumentNullException.ThrowIfNull(lugares);
        criterio ??= resultadoDeChamada && parecer.Parecer?.BancaId == bancaId ? CriterioDeAtribuicaoDoRecurso.QuemAvaliou : null;
        if (criterio != CriterioDeAtribuicaoDoRecurso.QuemAvaliou) { return new(SituacaoDaReservaDoRecurso.Livre); }
        if (parecer.Situacao == SituacaoDoParecerDaDecisao.Desconhecido) { return new(SituacaoDaReservaDoRecurso.SoPorDesignacao); }
        if (parecer.Parecer is not { } conhecido || conhecido.BancaId != bancaId) { return new(SituacaoDaReservaDoRecurso.Livre); }
        DesignacaoNaBanca? designacao = lugares.DesignacaoQueRespondePor(conhecido.DesignacaoId);
        return designacao is null ? new(SituacaoDaReservaDoRecurso.ReservadoSemPessoaApta) : new(SituacaoDaReservaDoRecurso.Reservado, designacao, designacao.Id != conhecido.DesignacaoId);
    }
}

public enum SituacaoDaReservaDoRecurso
{
    Livre,
    Reservado,
    ReservadoSemPessoaApta,
    SoPorDesignacao,
}
