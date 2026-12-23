namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O encerramento da votação de uma proposta, com o sentido apurado e a contagem. Só existe depois de encerrada.</summary>
public sealed class VotacaoDoJulgamento : IForensicEntity
{
    private (SentidoDoMotivo Sentido, int Favoraveis, int Desfavoraveis)? _apurado;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }

    /// <summary>O sentido apurado, quando a linha guarda o resultado em claro. Os dois totais o acompanham.</summary>
    public SentidoDoMotivo? SentidoApuradoEmClaro { get; private set; }

    public int? FavoraveisEmClaro { get; private set; }
    public int? DesfavoraveisEmClaro { get; private set; }
    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <exception cref="InvalidOperationException">A votação foi lida do banco sem decifrar o resultado.</exception>
    public SentidoDoMotivo SentidoApurado => Apurado.Sentido;

    public int Favoraveis => Apurado.Favoraveis;
    public int Desfavoraveis => Apurado.Desfavoraveis;

    /// <summary>Os integrantes da banca que não votaram, inclusive a presidência substituída quando ninguém votou pelo lugar dela.</summary>
    public int Ausentes { get; private init; }

    public DateTimeOffset EncerradaEm { get; private init; }

    /// <summary>Quem encerrou; nulo, como a conta, quando a votação se encerrou sozinha com o último voto.</summary>
    public string? EncerradaPorEmissor { get; private init; }

    public string? EncerradaPorContaId { get; private init; }

    private (SentidoDoMotivo Sentido, int Favoraveis, int Desfavoraveis) Apurado =>
        _apurado ?? EmClaro ?? throw new InvalidOperationException($"O resultado da votação {Id} não foi decifrado.");

    private (SentidoDoMotivo Sentido, int Favoraveis, int Desfavoraveis)? EmClaro =>
        (SentidoApuradoEmClaro, FavoraveisEmClaro, DesfavoraveisEmClaro) is ({ } sentido, { } favoraveis, { } desfavoraveis)
            ? (sentido, favoraveis, desfavoraveis)
            : null;

    private VotacaoDoJulgamento() { }

    public static VotacaoDoJulgamento Criar(Guid propostaId, SentidoDoMotivo sentidoApurado, int favoraveis, int desfavoraveis,
        int ausentes, PessoaDaBanca? encerradaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegative(ausentes);
        return new()
        {
            PropostaId = propostaId,
            _apurado = (sentidoApurado, favoraveis, desfavoraveis),
            Ausentes = ausentes,
            EncerradaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            EncerradaPorEmissor = encerradaPor?.Emissor,
            EncerradaPorContaId = encerradaPor?.ContaId,
        };
    }

    /// <summary>Prepara a gravação em claro; só o repositório, ao gravar, chama.</summary>
    internal void GuardarEmClaro()
    {
        (SentidoApuradoEmClaro, FavoraveisEmClaro, DesfavoraveisEmClaro) = Apurado;
        (ResultadoCifrado, ResultadoHmac) = (null, null);
    }

    /// <summary>Prepara a gravação cifrada; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        _apurado = Apurado;
        (SentidoApuradoEmClaro, FavoraveisEmClaro, DesfavoraveisEmClaro) = (null, null, null);
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(SentidoDoMotivo sentidoApurado, int favoraveis, int desfavoraveis)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _apurado = (sentidoApurado, favoraveis, desfavoraveis);
    }
}
