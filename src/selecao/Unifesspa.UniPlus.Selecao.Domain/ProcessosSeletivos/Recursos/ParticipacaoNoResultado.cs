namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>
/// O que o sistema sabe da pessoa no resultado publicado: se participou, e com quais decisões; se não participou; ou que ainda
/// não consegue responder.
/// </summary>
public sealed record ParticipacaoNoResultado
{
    private ParticipacaoNoResultado(bool conhecida, IReadOnlyList<DecisaoDaPessoa> decisoes)
    {
        Conhecida = conhecida;
        Decisoes = decisoes;
    }

    /// <summary>O sistema ainda não consegue dizer se a pessoa participou, nem com quais decisões.</summary>
    public static ParticipacaoNoResultado Desconhecida { get; } = new(false, []);

    public static ParticipacaoNoResultado NaoParticipou { get; } = new(true, []);

    public bool Conhecida { get; }

    /// <summary>As decisões da pessoa no resultado; vazia quando ela não participou ou quando a participação é desconhecida.</summary>
    public IReadOnlyList<DecisaoDaPessoa> Decisoes { get; }

    /// <exception cref="ArgumentException">Quem participou tem ao menos uma decisão.</exception>
    public static ParticipacaoNoResultado Com(params IReadOnlyList<DecisaoDaPessoa> decisoes)
    {
        ArgumentNullException.ThrowIfNull(decisoes);
        return decisoes.Count > 0
            ? new(true, decisoes)
            : throw new ArgumentException("Quem participou do resultado tem ao menos uma decisão.", nameof(decisoes));
    }
}
