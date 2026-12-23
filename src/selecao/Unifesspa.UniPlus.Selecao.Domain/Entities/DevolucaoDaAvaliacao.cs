namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O registro de que quem conduz a banca devolveu um cadastro concluído para nova análise. Não se altera nem se exclui.</summary>
public sealed class DevolucaoDaAvaliacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>O parecer que valia até a devolução.</summary>
    public Guid ParecerId { get; private init; }

    public string DevolvidaPorEmissor { get; private init; } = null!;
    public string DevolvidaPorContaId { get; private init; } = null!;
    public DateTimeOffset DevolvidaEm { get; private init; }

    /// <summary>O <see cref="ConteudoDaDevolucao"/> cifrado.</summary>
    public TextoSensivelCifrado Justificativa { get; private init; } = null!;

    private DevolucaoDaAvaliacao() { }

    /// <summary>O registro da devolução; <see cref="AvaliacaoDaConvocacao.Devolver"/> retira o parecer de vigente.</summary>
    public static DevolucaoDaAvaliacao DoParecerVigente(AvaliacaoDaConvocacao avaliacao, Guid id, PessoaDaBanca quemDevolve,
        TextoSensivelCifrado justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(quemDevolve);
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        return new()
        {
            Id = id,
            AvaliacaoId = avaliacao.Id,
            ParecerId = avaliacao.ParecerVigenteId ?? throw new InvalidOperationException("A devolução exige um parecer vigente."),
            DevolvidaPorEmissor = quemDevolve.Emissor,
            DevolvidaPorContaId = quemDevolve.ContaId,
            DevolvidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Justificativa = justificativa,
        };
    }
}
