namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

/// <summary>O registro de que quem conduz a banca devolveu um cadastro decidido para nova análise. Não se altera nem se exclui.</summary>
public sealed class DevolucaoDaAvaliacao : IForensicEntity
{
    public Guid Id { get; private init; }
    public Guid AvaliacaoId { get; private init; }

    /// <summary>O parecer que valia até a devolução; nulo quando se devolve uma votação sem parecer.</summary>
    public Guid? ParecerId { get; private init; }

    /// <summary>A votação devolvida sem parecer; nula quando a devolução é de um parecer.</summary>
    public Guid? VotacaoId { get; private init; }

    public string DevolvidaPorEmissor { get; private init; } = null!;
    public string DevolvidaPorContaId { get; private init; } = null!;
    public DateTimeOffset DevolvidaEm { get; private init; }

    /// <summary>O <see cref="ConteudoDaDevolucao"/> cifrado.</summary>
    public TextoSensivelCifrado Justificativa { get; private init; } = null!;

    private DevolucaoDaAvaliacao() { }

    /// <summary>A devolução do parecer que vale; <see cref="AvaliacaoDaConvocacao.Devolver"/> o retira de vigente.</summary>
    public static DevolucaoDaAvaliacao DoParecerVigente(AvaliacaoDaConvocacao avaliacao, Guid id, PessoaDaBanca quemDevolve,
        TextoSensivelCifrado justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        Guid parecer = avaliacao.ParecerVigenteId ?? throw new InvalidOperationException("A devolução exige um parecer vigente.");
        return Nova(avaliacao.Id, id, quemDevolve, justificativa, instante, parecerId: parecer);
    }

    /// <summary>A devolução da votação que decidiu o cadastro e ainda não tem parecer.</summary>
    /// <remarks>Quem chama passa a <see cref="VotacoesDaAvaliacao.Decisiva"/>, que deixa de fora a votação já devolvida.</remarks>
    public static DevolucaoDaAvaliacao DaVotacaoSemParecer(AvaliacaoDaConvocacao avaliacao, VotacaoDaAvaliacao votacao, Guid id,
        PessoaDaBanca quemDevolve, TextoSensivelCifrado justificativa, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentNullException.ThrowIfNull(votacao);
        if (votacao.AvaliacaoId != avaliacao.Id || votacao.AbreNovaVotacao)
        {
            throw new ArgumentException("A votação não decidiu esta avaliação.", nameof(votacao));
        }

        return avaliacao.ParecerVigenteId is null
            ? Nova(avaliacao.Id, id, quemDevolve, justificativa, instante, votacaoId: votacao.Id)
            : throw new InvalidOperationException("O cadastro com parecer se devolve pelo parecer.");
    }

    private static DevolucaoDaAvaliacao Nova(Guid avaliacaoId, Guid id, PessoaDaBanca quemDevolve, TextoSensivelCifrado justificativa,
        DateTimeOffset instante, Guid? parecerId = null, Guid? votacaoId = null)
    {
        ArgumentNullException.ThrowIfNull(quemDevolve);
        ArgumentOutOfRangeException.ThrowIfEqual(id, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(instante, default);
        return new()
        {
            Id = id,
            AvaliacaoId = avaliacaoId,
            ParecerId = parecerId,
            VotacaoId = votacaoId,
            DevolvidaPorEmissor = quemDevolve.Emissor,
            DevolvidaPorContaId = quemDevolve.ContaId,
            DevolvidaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            Justificativa = justificativa,
        };
    }
}
