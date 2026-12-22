namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um registro de voto em um lugar da banca, sobre uma proposta. Só o último registro do lugar vale.</summary>
public sealed class VotoDoJulgamento : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public Guid LugarId { get; private init; }

    /// <summary>A posição deste registro entre os do mesmo lugar, a partir de 1.</summary>
    public int NumeroNoLugar { get; private init; }

    public Guid DesignacaoDeQuemVotouId { get; private init; }
    public FuncaoNaBanca FuncaoDoVoto { get; private init; }

    /// <summary>O sentido do voto; nulo quando a pessoa passou a votar por outro lugar e deixou este livre.</summary>
    public SentidoDoMotivo? Sentido { get; private init; }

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
            Sentido = sentido,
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
}
