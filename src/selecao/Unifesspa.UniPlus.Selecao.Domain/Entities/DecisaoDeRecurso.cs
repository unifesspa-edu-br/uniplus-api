namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A decisão que conclui o julgamento, no sentido apurado na votação.</summary>
/// <remarks>A banca e a versão que o regeram são as do encaminhamento da proposta decidida.</remarks>
public sealed class DecisaoDeRecurso : IForensicEntity
{
    private (SentidoDoMotivo Sentido, Guid MotivoId)? _resultado;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid JulgamentoId { get; private init; }
    public Guid PropostaId { get; private init; }

    /// <summary>A votação que apurou o sentido; nula quando uma só pessoa decide, sem votação.</summary>
    public Guid? VotacaoId { get; private init; }

    /// <summary>O sentido, quando a linha guarda o resultado em claro. O motivo o acompanha.</summary>
    public SentidoDoMotivo? SentidoEmClaro { get; private set; }

    public Guid? MotivoIdEmClaro { get; private set; }
    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <exception cref="InvalidOperationException">A decisão foi lida do banco sem decifrar o resultado.</exception>
    public SentidoDoMotivo Sentido => Resultado.Sentido;

    /// <summary>O motivo no cadastro, entre os que o processo escolheu.</summary>
    public Guid MotivoId => Resultado.MotivoId;

    public TextoSensivelCifrado Justificativa { get; private init; } = null!;
    public string DecididaPorEmissor { get; private init; } = null!;
    public string DecididaPorContaId { get; private init; } = null!;
    public DateTimeOffset DecididaEm { get; private init; }

    private (SentidoDoMotivo Sentido, Guid MotivoId) Resultado =>
        _resultado ?? EmClaro ?? throw new InvalidOperationException($"O resultado da decisão {Id} não foi decifrado.");

    private (SentidoDoMotivo Sentido, Guid MotivoId)? EmClaro =>
        (SentidoEmClaro, MotivoIdEmClaro) is ({ } sentido, { } motivoId) ? (sentido, motivoId) : null;

    private DecisaoDeRecurso() { }

    public static DecisaoDeRecurso Criar(Guid julgamentoId, VotacaoDoJulgamento votacao, Guid motivoId,
        TextoSensivelCifrado justificativa, PessoaDaBanca decididaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(julgamentoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(votacao);
        ArgumentOutOfRangeException.ThrowIfEqual(motivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(justificativa);
        ArgumentNullException.ThrowIfNull(decididaPor);
        return new(votacao, decididaPor)
        {
            JulgamentoId = julgamentoId,
            _resultado = (votacao.SentidoApurado, motivoId),
            Justificativa = justificativa,
            DecididaEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private DecisaoDeRecurso(VotacaoDoJulgamento votacao, PessoaDaBanca decididaPor)
    {
        PropostaId = votacao.PropostaId;
        VotacaoId = votacao.Id;
        DecididaPorEmissor = decididaPor.Emissor;
        DecididaPorContaId = decididaPor.ContaId;
    }

    /// <summary>Prepara a gravação em claro; só o repositório, ao gravar, chama.</summary>
    internal void GuardarEmClaro()
    {
        (SentidoEmClaro, MotivoIdEmClaro) = Resultado;
        (ResultadoCifrado, ResultadoHmac) = (null, null);
    }

    /// <summary>Prepara a gravação cifrada; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        _resultado = Resultado;
        (SentidoEmClaro, MotivoIdEmClaro) = (null, null);
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(SentidoDoMotivo sentido, Guid motivoId)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _resultado = (sentido, motivoId);
    }
}
