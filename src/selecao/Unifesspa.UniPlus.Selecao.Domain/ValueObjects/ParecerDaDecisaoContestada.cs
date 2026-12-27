namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O que se sabe sobre o último parecer da decisão contestada.</summary>
public sealed record ParecerDaDecisaoContestada
{
    private ParecerDaDecisaoContestada(SituacaoDoParecerDaDecisao situacao, UltimoParecer? parecer)
    {
        Situacao = situacao;
        Parecer = parecer;
    }

    public SituacaoDoParecerDaDecisao Situacao { get; }
    public UltimoParecer? Parecer { get; }

    public static ParecerDaDecisaoContestada Conhecido(UltimoParecer parecer) =>
        new(SituacaoDoParecerDaDecisao.Conhecido, parecer ?? throw new ArgumentNullException(nameof(parecer)));

    public static ParecerDaDecisaoContestada SemParecer { get; } = new(SituacaoDoParecerDaDecisao.SemParecer, null);
    public static ParecerDaDecisaoContestada Desconhecido { get; } = new(SituacaoDoParecerDaDecisao.Desconhecido, null);
}

public enum SituacaoDoParecerDaDecisao
{
    Conhecido,
    SemParecer,
    Desconhecido,
}
