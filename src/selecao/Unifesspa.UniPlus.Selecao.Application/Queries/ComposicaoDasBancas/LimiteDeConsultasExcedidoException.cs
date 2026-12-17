namespace Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;

/// <summary>
/// A pessoa já fez todas as consultas de conta do período. Leva o que falta para o período vencer, que a resposta 429
/// informa em <c>Retry-After</c>; a mensagem é fixa e não leva dado de ninguém.
/// </summary>
public sealed class LimiteDeConsultasExcedidoException : Exception
{
    private const string MensagemFixa = "O limite de consultas de conta do período foi atingido.";

    public LimiteDeConsultasExcedidoException(TimeSpan tempoRestante) : base(MensagemFixa) =>
        TempoRestante = tempoRestante;

    /// <summary>O que falta para o período vencer e a contagem recomeçar.</summary>
    public TimeSpan TempoRestante { get; }
}
