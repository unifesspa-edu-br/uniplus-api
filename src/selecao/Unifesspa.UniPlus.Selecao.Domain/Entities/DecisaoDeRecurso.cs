namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A decisão que conclui o julgamento: no sentido apurado na votação ou, onde uma só pessoa decide, no do motivo que ela
/// escolheu.
/// </summary>
/// <remarks>A banca e a versão que o regeram são as do encaminhamento da proposta decidida.</remarks>
public sealed class DecisaoDeRecurso : IForensicEntity
{
    private (SentidoDoMotivo Sentido, Guid MotivoId, Guid? AtoQueAtendeuId)? _resultado;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid PropostaId { get; private init; }

    /// <summary>A votação que apurou o sentido; nula quando uma só pessoa decide.</summary>
    public Guid? VotacaoId { get; private init; }

    /// <summary>O sentido, o motivo e o ato, cifrados; nulo na decisão nova, até o repositório os cifrar.</summary>
    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <exception cref="InvalidOperationException">A decisão foi lida do banco sem decifrar o resultado.</exception>
    public SentidoDoMotivo Sentido => Resultado.Sentido;

    /// <summary>O motivo no cadastro, entre os que o processo escolheu.</summary>
    public Guid MotivoId => Resultado.MotivoId;

    /// <summary>O ato publicado que já tinha atendido o pedido; nulo quando nenhum atendeu.</summary>
    public Guid? AtoQueAtendeuId => Resultado.AtoQueAtendeuId;

    public TextoSensivelCifrado Justificativa { get; private init; } = null!;
    public string DecididaPorEmissor { get; private init; } = null!;
    public string DecididaPorContaId { get; private init; } = null!;
    public DateTimeOffset DecididaEm { get; private init; }

    private (SentidoDoMotivo Sentido, Guid MotivoId, Guid? AtoQueAtendeuId) Resultado =>
        _resultado ?? throw new InvalidOperationException($"O resultado da decisão {Id} não foi decifrado.");

    private DecisaoDeRecurso() { }

    public static DecisaoDeRecurso Criar(Guid julgamentoId, VotacaoDoJulgamento votacao, Guid motivoId,
        TextoSensivelCifrado justificativa, PessoaDaBanca decididaPor, DateTimeOffset instante, Guid? atoQueAtendeuId = null)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(votacao);
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(decididaPor);
        if (atoQueAtendeuId == Guid.Empty) { throw new ArgumentOutOfRangeException(nameof(atoQueAtendeuId)); }
        return new(votacao.PropostaId, decididaPor)
        {
            JulgamentoId = julgamentoId,
            VotacaoId = votacao.Id,
            _resultado = (votacao.SentidoApurado, motivoId, atoQueAtendeuId),
            Justificativa = justificativa,
            DecididaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    /// <summary>A decisão de uma só pessoa sobre a proposta, sem votação: o sentido é o do motivo escolhido.</summary>
    public static DecisaoDeRecurso CriarSemVotacao(PropostaDoJulgamento proposta, MotivoDeDecisaoDoProcesso motivo,
        TextoSensivelCifrado justificativa, PessoaDaBanca decididaPor, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(proposta);
        ArgumentNullException.ThrowIfNull(motivo);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(decididaPor);
        return new(proposta.Id, decididaPor)
        {
            JulgamentoId = proposta.JulgamentoId,
            _resultado = (motivo.Sentido, motivo.MotivoDeDecisaoOrigemId, AtoQueAtendeuId: null),
            Justificativa = justificativa,
            DecididaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DecisaoDeRecurso(Guid propostaId, PessoaDaBanca decididaPor)
    {
        PropostaId = propostaId;
        DecididaPorEmissor = decididaPor.Emissor;
        DecididaPorContaId = decididaPor.ContaId;
    }

    /// <summary>Guarda o resultado cifrado; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(SentidoDoMotivo sentido, Guid motivoId, Guid? atoQueAtendeuId)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _resultado = (sentido, motivoId, atoQueAtendeuId);
    }
}
