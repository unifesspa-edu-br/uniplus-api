namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registro de que a pré-análise concluída voltou a ser conferida: por quem a concluiu, para rever o que a pessoa reenviou
/// (UNI-REQ-0645), ou por devolução de quem conduz a banca (UNI-REQ-0647). Só recebe inclusão.
/// </summary>
public sealed class ReaberturaDaPreAnalise : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A conclusão que deixou de encerrar a pré-análise.</summary>
    public Guid ConclusaoId { get; private init; }

    public string RegistradaPorEmissor { get; private init; } = null!;
    public string RegistradaPorContaId { get; private init; } = null!;
    public DateTimeOffset ReabertaEm { get; private init; }

    /// <summary>Por que quem conduz a banca devolveu, cifrado; vazio quando quem concluiu reabriu a própria pré-análise.</summary>
    public TextoSensivelCifrado? Justificativa { get; private init; }

    private ReaberturaDaPreAnalise() { }

    public static ReaberturaDaPreAnalise Da(Guid id, ConclusaoDaPreAnalise conclusao, PessoaDaBanca quemReabre,
        TextoSensivelCifrado? justificativa, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentNullException.ThrowIfNull(conclusao);
        ArgumentNullException.ThrowIfNull(quemReabre);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        return new()
        {
            Id = id,
            AvaliacaoId = conclusao.AvaliacaoId,
            ConclusaoId = conclusao.Id,
            RegistradaPorEmissor = quemReabre.Emissor,
            RegistradaPorContaId = quemReabre.ContaId,
            Justificativa = justificativa,
            ReabertaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }
}
