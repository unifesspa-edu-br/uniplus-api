namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

/// <summary>
/// Quanto cada comando da preparação do banco espera por uma tabela que outra transação está usando. O prazo é curto porque,
/// enquanto a preparação espera para trocar um gatilho ou uma restrição, as leituras novas da mesma tabela também ficam paradas.
/// </summary>
public sealed class EsperaNaPreparacaoDoBancoOptions
{
    public const string SectionName = "UniPlus:Migrations";

    internal static readonly TimeSpan MaximoPorTabelaEmUso = TimeSpan.FromSeconds(5);

    /// <summary>O prazo de cada espera; esgotado, o script é desfeito e tentado de novo.</summary>
    public TimeSpan EsperaMaximaPorTabelaEmUso { get; init; } = TimeSpan.FromSeconds(1);

    internal long EsperaPorTabelaEmUsoEmMilissegundos => (long)Math.Ceiling(EsperaMaximaPorTabelaEmUso.TotalMilliseconds);

    // Zero desligaria o prazo no banco, e a espera voltaria a não ter fim.
    internal static bool EsperaPorTabelaEmUsoEhValida(EsperaNaPreparacaoDoBancoOptions opcoes) =>
        opcoes.EsperaMaximaPorTabelaEmUso > TimeSpan.Zero && opcoes.EsperaMaximaPorTabelaEmUso <= MaximoPorTabelaEmUso;
}
