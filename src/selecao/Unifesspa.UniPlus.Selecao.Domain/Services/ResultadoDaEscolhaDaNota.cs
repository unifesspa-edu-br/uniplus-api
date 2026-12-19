namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ResultadoDaEscolhaDaNota(
    IReadOnlyList<int> Restantes, DecisaoDaEscolhaDaNota Decisao, string? AreaQueDecidiu);
