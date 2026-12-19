namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ApuracaoDoLote(
    IReadOnlyList<AvaliacaoApurada> Avaliacoes,
    IReadOnlyList<AvaliacaoDaLinhaEmConflito> LinhasEmConflito);
