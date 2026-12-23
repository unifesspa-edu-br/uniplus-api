namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um registro de voto em um lugar da banca, sobre uma proposta. Só o último registro do lugar vale.</summary>
public sealed class VotoDoJulgamento : IForensicEntity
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

    /// <summary>O sentido, quando a linha o guarda em claro.</summary>
    public SentidoDoMotivo? SentidoEmClaro { get; private set; }

    public byte[]? ResultadoCifrado { get; private set; }

    /// <summary>Prende o conteúdo cifrado a este registro.</summary>
    public byte[]? ResultadoHmac { get; private set; }

    /// <summary>O sentido do voto; nulo quando a pessoa deixou o lugar.</summary>
    /// <exception cref="InvalidOperationException">O voto foi lido do banco sem decifrar o sentido.</exception>
    public SentidoDoMotivo? Sentido => DeixouOLugar
        ? null
        : _sentido ?? SentidoEmClaro ?? throw new InvalidOperationException($"O sentido do voto {Id} não foi decifrado.");

    public string RegistradoPorEmissor { get; private init; } = null!;
    public string RegistradoPorContaId { get; private init; } = null!;
    public DateTimeOffset RegistradoEm { get; private init; }

    private VotoDoJulgamento() { }

    public static VotoDoJulgamento Criar(Guid propostaId, LugarDeVoto lugar, int numeroNoLugar, SentidoDoMotivo? sentido,
        PessoaDaBanca pessoa, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(lugar);
        ArgumentOutOfRangeException.ThrowIfLessThan(numeroNoLugar, 1);
        ArgumentNullException.ThrowIfNull(pessoa);
        return new(lugar, pessoa)
        {
            PropostaId = propostaId,
            NumeroNoLugar = numeroNoLugar,
            DeixouOLugar = sentido is null,
            _sentido = sentido,
            RegistradoEm = JanelaDeTempo.EmUtc(instante)!.Value,
        };
    }

    private VotoDoJulgamento(LugarDeVoto lugar, PessoaDaBanca pessoa)
    {
        LugarId = lugar.LugarId;
        DesignacaoDeQuemVotouId = lugar.DesignacaoDeQuemVotaId;
        FuncaoDoVoto = lugar.FuncaoDoVoto;
        RegistradoPorEmissor = pessoa.Emissor;
        RegistradoPorContaId = pessoa.ContaId;
    }

    internal bool FoiRegistradoPor(PessoaDaBanca pessoa) =>
        string.Equals(RegistradoPorEmissor, pessoa.Emissor, StringComparison.Ordinal) &&
        string.Equals(RegistradoPorContaId, pessoa.ContaId, StringComparison.Ordinal);

    internal bool EhDoMesmoLugarEPessoa(VotoDoJulgamento outro) =>
        LugarId == outro.LugarId && FoiRegistradoPor(new PessoaDaBanca(outro.RegistradoPorEmissor, outro.RegistradoPorContaId));

    /// <summary>Prepara a gravação em claro; só o repositório, ao gravar, chama.</summary>
    internal void GuardarEmClaro()
    {
        SentidoEmClaro = Sentido;
        (ResultadoCifrado, ResultadoHmac) = (null, null);
    }

    /// <summary>Prepara a gravação cifrada; só o repositório, ao gravar, chama.</summary>
    internal void GuardarCifrado(byte[] cifrado, byte[] hmac)
    {
        ArgumentNullException.ThrowIfNull(cifrado);
        ArgumentNullException.ThrowIfNull(hmac);
        if (DeixouOLugar) { throw new InvalidOperationException($"O registro {Id} deixou o lugar e não tem sentido a cifrar."); }
        _sentido = Sentido;
        SentidoEmClaro = null;
        (ResultadoCifrado, ResultadoHmac) = (cifrado, hmac);
    }

    /// <summary>Devolve o resultado decifrado; só o repositório, ao ler, chama.</summary>
    internal void Restaurar(SentidoDoMotivo sentido)
    {
        if (ResultadoCifrado is null) { throw new InvalidOperationException($"O resultado do registro {Id} não está cifrado."); }
        _sentido = sentido;
    }
}
