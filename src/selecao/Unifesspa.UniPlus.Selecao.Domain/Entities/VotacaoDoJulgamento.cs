namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O encerramento da votação de uma proposta, com o sentido apurado e a contagem. Só existe depois de encerrada.</summary>
public sealed class VotacaoDoJulgamento : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public SentidoDoMotivo SentidoApurado { get; private init; }
    public int Favoraveis { get; private init; }
    public int Desfavoraveis { get; private init; }

    /// <summary>Os integrantes da banca que não votaram, inclusive a presidência substituída pelo vice.</summary>
    public int Ausentes { get; private init; }

    public DateTimeOffset EncerradaEm { get; private init; }

    /// <summary>Quem encerrou; nulo, como a conta, quando a votação se encerrou sozinha com o último voto.</summary>
    public string? EncerradaPorEmissor { get; private init; }

    public string? EncerradaPorContaId { get; private init; }

    private VotacaoDoJulgamento() { }

    public static VotacaoDoJulgamento Criar(Guid propostaId, SentidoDoMotivo sentidoApurado, int favoraveis, int desfavoraveis,
        int ausentes, PessoaDaBanca? encerradaPor, DateTimeOffset instante)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfNegative(ausentes);
        return new()
        {
            PropostaId = propostaId,
            SentidoApurado = sentidoApurado,
            Favoraveis = favoraveis,
            Desfavoraveis = desfavoraveis,
            Ausentes = ausentes,
            EncerradaEm = JanelaDeTempo.EmUtc(instante)!.Value,
            EncerradaPorEmissor = encerradaPor?.Emissor,
            EncerradaPorContaId = encerradaPor?.ContaId,
        };
    }
}
