namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ReenvioDaDecisaoSobreNota : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid DecisaoId { get; private init; }
    public string ReenviadaPorEmissor { get; private init; } = null!;
    public string ReenviadaPorContaId { get; private init; } = null!;
    public DateTimeOffset ReenviadaEm { get; private init; }
    public ResultadoDoReenvioDaDecisao Resultado { get; private init; }
    public CausaDaDecisaoPorAplicar? Causa { get; private init; }

    private ReenvioDaDecisaoSobreNota() { }

    public static ReenvioDaDecisaoSobreNota Registrar(Guid decisaoId, PessoaDaBanca quemReenvia, DateTimeOffset instante,
        ResultadoDoReenvioDaDecisao resultado, CausaDaDecisaoPorAplicar? causa)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(decisaoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(quemReenvia);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        ExigirCausaDoResultado(resultado, causa);
        return new()
        {
            DecisaoId = decisaoId,
            ReenviadaPorEmissor = quemReenvia.Emissor,
            ReenviadaPorContaId = quemReenvia.ContaId,
            ReenviadaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Resultado = resultado,
            Causa = causa,
        };
    }

    private static void ExigirCausaDoResultado(ResultadoDoReenvioDaDecisao resultado, CausaDaDecisaoPorAplicar? causa)
    {
        if (!Enum.IsDefined(resultado) || (causa is { } c && !Enum.IsDefined(c))) throw new ArgumentOutOfRangeException(nameof(resultado));
        if ((resultado is ResultadoDoReenvioDaDecisao.Impedida or ResultadoDoReenvioDaDecisao.Falhou) != causa.HasValue
            || causa == CausaDaDecisaoPorAplicar.AplicacaoNaoConfirmada
            || (resultado == ResultadoDoReenvioDaDecisao.Falhou && causa != CausaDaDecisaoPorAplicar.FalhaTecnica))
            throw new ArgumentException("O resultado e a causa não correspondem.", nameof(causa));
    }
}
