namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Results;

public sealed record ApuracaoParcialDaHomologacao
{
    public ApuracaoParcialDaHomologacao(PropostasDaHomologacao propostas, IReadOnlyList<InscricaoNaoApurada> naoApuradas)
    {
        ArgumentNullException.ThrowIfNull(propostas);
        ArgumentNullException.ThrowIfNull(naoApuradas);
        Propostas = propostas;
        NaoApuradas = Array.AsReadOnly(naoApuradas.OrderBy(static item => item.InscricaoId).ToArray());
    }

    public PropostasDaHomologacao Propostas { get; }
    public IReadOnlyList<InscricaoNaoApurada> NaoApuradas { get; }
}

public sealed record InscricaoNaoApurada
{
    public InscricaoNaoApurada(Guid inscricaoId, DomainError causa)
    {
        ArgumentNullException.ThrowIfNull(causa);
        InscricaoId = inscricaoId;
        Causa = causa;
    }

    public Guid InscricaoId { get; }
    public DomainError Causa { get; }
}
