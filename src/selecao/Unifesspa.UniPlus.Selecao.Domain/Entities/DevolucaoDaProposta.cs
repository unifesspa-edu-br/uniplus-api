namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A devolução de uma proposta para que se faça outra: por defeito percebido antes do encerramento da votação, ou porque a
/// votação foi favorável e a proposta não melhora o que a pessoa contestou.
/// </summary>
public sealed class DevolucaoDaProposta : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public TextoSensivelCifrado Justificativa { get; private init; } = null!;
    public string DevolvidaPorEmissor { get; private init; } = null!;
    public string DevolvidaPorContaId { get; private init; } = null!;
    public DateTimeOffset DevolvidaEm { get; private init; }

    private DevolucaoDaProposta() { }

    public static DevolucaoDaProposta Criar(Guid propostaId, TextoSensivelCifrado justificativa, PessoaDaBanca devolvidaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(devolvidaPor);
        return new()
        {
            PropostaId = propostaId,
            Justificativa = justificativa,
            DevolvidaPorEmissor = devolvidaPor.Emissor,
            DevolvidaPorContaId = devolvidaPor.ContaId,
            DevolvidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }
}
