namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

/// <summary>
/// O estado do aceite do papel de assinante. A <see cref="RevisaoAtual"/> só cresce (transferência e reativação abrem
/// uma revisão nova); a <see cref="RevisaoConfirmada"/> é a última que a pessoa confirmou, zero se nunca confirmou.
/// A conta (emissor e código) fica vinculada no primeiro aceite e os dois campos andam juntos.
/// </summary>
public sealed record AceiteDoPapelDeAssinante
{
    public int RevisaoAtual { get; private init; }
    public int RevisaoConfirmada { get; private init; }
    public DateTimeOffset? PrimeiroAceiteEm { get; private init; }
    public DateTimeOffset? UltimoAceiteEm { get; private init; }
    public string? ContaEmissor { get; private init; }
    public string? ContaCodigo { get; private init; }

    private AceiteDoPapelDeAssinante()
    {
    }

    public bool Vigente => RevisaoConfirmada == RevisaoAtual;

    public bool Pendente => !Vigente;

    public bool JaAceitou => PrimeiroAceiteEm is not null;

    public bool ContaVinculada => ContaCodigo is not null;

    public static AceiteDoPapelDeAssinante Inicial() => new() { RevisaoAtual = 1 };

    /// <summary>Reconstrói o aceite gravado, sem conferir de novo as regras de transição.</summary>
    public static AceiteDoPapelDeAssinante Reidratar(
        int revisaoAtual, int revisaoConfirmada, DateTimeOffset? primeiroAceiteEm, DateTimeOffset? ultimoAceiteEm,
        string? contaEmissor, string? contaCodigo) =>
        new()
        {
            RevisaoAtual = revisaoAtual,
            RevisaoConfirmada = revisaoConfirmada,
            PrimeiroAceiteEm = primeiroAceiteEm,
            UltimoAceiteEm = ultimoAceiteEm,
            ContaEmissor = contaEmissor,
            ContaCodigo = contaCodigo,
        };

    public AceiteDoPapelDeAssinante ComNovaRevisao() => this with { RevisaoAtual = RevisaoAtual + 1 };

    public bool VinculadoA(string emissor, string codigoDaConta) =>
        string.Equals(ContaEmissor, emissor, StringComparison.Ordinal)
        && string.Equals(ContaCodigo, codigoDaConta, StringComparison.Ordinal);

    public AceiteDoPapelDeAssinante ConfirmadoPor(string emissor, string codigoDaConta, DateTimeOffset instante) =>
        this with
        {
            RevisaoConfirmada = RevisaoAtual,
            PrimeiroAceiteEm = PrimeiroAceiteEm ?? instante,
            UltimoAceiteEm = instante,
            ContaEmissor = emissor,
            ContaCodigo = codigoDaConta,
        };
}
