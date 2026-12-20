namespace Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record ResultadoDaEscolhaDaNota(
    IReadOnlyList<int> Restantes, MotivoDaIndicacaoDaNota Decisao, string? AreaQueDecidiu);
