namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A decisão que conclui o julgamento, no sentido apurado na votação. Guarda a banca e a versão que o regeram.</summary>
public sealed class DecisaoDeRecurso : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid PropostaId { get; private init; }

    /// <summary>A votação que apurou o sentido; nula quando uma só pessoa decide, sem votação.</summary>
    public Guid? VotacaoId { get; private init; }

    public SentidoDoMotivo Sentido { get; private init; }

    /// <summary>O motivo no cadastro, entre os que o processo escolheu.</summary>
    public Guid MotivoId { get; private init; }

    public TextoSensivelCifrado Justificativa { get; private init; } = null!;
    public Guid BancaId { get; private init; }
    public Guid VersaoRegenteId { get; private init; }
    public string DecididaPorEmissor { get; private init; } = null!;
    public string DecididaPorContaId { get; private init; } = null!;
    public DateTimeOffset DecididaEm { get; private init; }

    private DecisaoDeRecurso() { }

    public static DecisaoDeRecurso Criar(EncaminhamentoDoRecurso encaminhamento, VotacaoDoJulgamento votacao, Guid motivoId,
        TextoSensivelCifrado justificativa, PessoaDaBanca decididaPor, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(encaminhamento);
        ArgumentNullException.ThrowIfNull(votacao);
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(decididaPor);
        return new(encaminhamento, votacao, decididaPor)
        {
            MotivoId = motivoId,
            Justificativa = justificativa,
            DecididaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DecisaoDeRecurso(EncaminhamentoDoRecurso encaminhamento, VotacaoDoJulgamento votacao, PessoaDaBanca decididaPor)
    {
        JulgamentoId = encaminhamento.JulgamentoId;
        BancaId = encaminhamento.BancaId;
        VersaoRegenteId = encaminhamento.VersaoRegenteId;
        PropostaId = votacao.PropostaId;
        VotacaoId = votacao.Id;
        Sentido = votacao.SentidoApurado;
        DecididaPorEmissor = decididaPor.Emissor;
        DecididaPorContaId = decididaPor.ContaId;
    }
}
