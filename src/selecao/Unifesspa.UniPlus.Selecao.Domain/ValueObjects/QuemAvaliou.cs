namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>
/// Quem avaliou a pessoa na decisão que o recurso contesta. Faltando o registro de alguma avaliação, o conhecimento é
/// incompleto: quem foi registrado conta, e nunca se supõe que mais ninguém avaliou.
/// </summary>
public sealed class QuemAvaliou
{
    private readonly IReadOnlyList<PessoaDaBanca> _pessoas;

    private QuemAvaliou(IReadOnlyList<PessoaDaBanca> pessoas, bool completo) => (_pessoas, EhConhecido) = (pessoas, completo);

    public static QuemAvaliou Desconhecido { get; } = new([], completo: false);

    /// <summary>Se o sistema sabe de todos os que avaliaram.</summary>
    public bool EhConhecido { get; }

    internal bool Inclui(PessoaDaBanca pessoa) => _pessoas.Any(pessoa.EhAMesmaPessoaQue);

    /// <param name="pessoas">Todos os que avaliaram; vazio só quando não houve o que avaliar.</param>
    public static QuemAvaliou Conhecido(IEnumerable<PessoaDaBanca> pessoas)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        return new([.. pessoas], completo: true);
    }

    /// <param name="pessoas">Os registrados, quando falta o registro de alguma avaliação.</param>
    public static QuemAvaliou Incompleto(IEnumerable<PessoaDaBanca> pessoas)
    {
        ArgumentNullException.ThrowIfNull(pessoas);
        return new([.. pessoas], completo: false);
    }

    /// <summary>
    /// Se alguém que atua na banca no instante avaliou a pessoa (UNI-REQ-0477). Havendo um integrante nessa condição, a banca
    /// inteira não julga o recurso dela. Falso só quer dizer que ninguém avaliou quando <see cref="EhConhecido"/>.
    /// </summary>
    internal bool IntegraABanca(LugaresDaBanca lugares)
    {
        ArgumentNullException.ThrowIfNull(lugares);
        return lugares.TemEmExercicioAlgumaDe(_pessoas);
    }
}
