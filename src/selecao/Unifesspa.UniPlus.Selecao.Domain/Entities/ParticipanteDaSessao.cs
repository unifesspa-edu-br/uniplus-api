namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A participação de uma pessoa convocada em uma sessão, pela avaliação que a banca faz dela. Não se altera nem se exclui: a troca
/// de sessão inclui outra participação, que cita a anterior.
/// </summary>
public sealed class ParticipanteDaSessao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid SessaoId { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>A participação que esta sucede, da mesma avaliação; nula na primeira.</summary>
    public Guid? ParticipacaoAnteriorId { get; private init; }

    /// <summary>Por que a pessoa, com presença registrada, saiu da sessão anterior; nulo nas demais participações.</summary>
    public TextoSensivelCifrado? MotivoDaRemarcacao { get; private init; }

    public string? IncluidaPorEmissor { get; private init; }
    public string? IncluidaPorContaId { get; private init; }
    public DateTimeOffset IncluidaEm { get; private init; }

    private ParticipanteDaSessao() { }

    public static ParticipanteDaSessao Incluir(
        Guid sessaoId, Guid avaliacaoId, Guid? participacaoAnteriorId, PessoaDaBanca? autor, DateTimeOffset instante,
        TextoSensivelCifrado? motivoDaRemarcacao = null)
    {
        if (participacaoAnteriorId is not null) ArgumentNullException.ThrowIfNull(autor);
        return new()
        {
            Id = Guid.CreateVersion7(),
            SessaoId = sessaoId,
            AvaliacaoId = avaliacaoId,
            ParticipacaoAnteriorId = participacaoAnteriorId,
            MotivoDaRemarcacao = motivoDaRemarcacao,
            IncluidaPorEmissor = autor?.Emissor,
            IncluidaPorContaId = autor?.ContaId,
            IncluidaEm = instante,
        };
    }
}
