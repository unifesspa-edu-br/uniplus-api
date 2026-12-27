namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um registro de voto em um lugar da banca, sobre uma proposta. Só o último registro do lugar vale.</summary>
public sealed class VotoDoJulgamento : IForensicEntity, IRegistroDeVoto
{
    private SentidoDoMotivo? _sentido;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public Guid LugarId { get; private init; }

    /// <summary>A posição deste registro entre os do mesmo lugar, a partir de 1.</summary>
    public int NumeroNoLugar { get; private init; }

    public Guid DesignacaoDeQuemVotouId { get; private init; }
    public FuncaoNaBanca FuncaoDoVoto { get; private init; }

    /// <summary>Se a pessoa passou a votar por outro lugar e deixou este livre. O registro então não tem sentido.</summary>
    public bool DeixouOLugar { get; private init; }

    /// <summary>O sentido cifrado; nulo quando a pessoa deixou o lugar e, no voto novo, até o repositório o cifrar.</summary>
    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <summary>O sentido do voto; nulo quando a pessoa deixou o lugar.</summary>
    /// <exception cref="InvalidOperationException">O voto foi lido do banco sem decifrar o sentido.</exception>
    public SentidoDoMotivo? Sentido => DeixouOLugar
        ? null
        : _sentido ?? throw new InvalidOperationException($"O sentido do voto {Id} não foi decifrado.");

    public string RegistradoPorEmissor { get; private init; } = null!;
    public string RegistradoPorContaId { get; private init; } = null!;
    public DateTimeOffset RegistradoEm { get; private init; }

    /// <summary>Ordem atribuída pelo banco ao registro do voto.</summary>
    public long OrdemDeRegistro { get; private set; }

    private VotoDoJulgamento() { }

    public static VotoDoJulgamento Criar(Guid propostaId, RegistroDeVotoNovo novo)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(novo);
        return new(novo) { PropostaId = propostaId };
    }

    private VotoDoJulgamento(RegistroDeVotoNovo novo)
    {
        (LugarId, DesignacaoDeQuemVotouId, FuncaoDoVoto) = novo.Lugar;
        NumeroNoLugar = novo.NumeroNoLugar;
        (_sentido, DeixouOLugar) = (novo.Sentido, novo.Sentido is null);
        (RegistradoPorEmissor, RegistradoPorContaId) = (novo.Pessoa.Emissor, novo.Pessoa.ContaId);
        RegistradoEm = JanelaDeTempo.EmUtc(novo.Instante)!.Value;
    }

    /// <summary>Guarda o sentido cifrado; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        if (DeixouOLugar) { throw new InvalidOperationException($"O registro {Id} deixou o lugar e não tem sentido a cifrar."); }
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(SentidoDoMotivo sentido)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _sentido = sentido;
    }
}
