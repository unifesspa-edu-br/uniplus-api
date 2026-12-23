namespace Unifesspa.UniPlus.Infrastructure.Core.DependencyInjection;

/// <summary>
/// Quanto a preparação do banco espera: por uma tabela que outra transação está usando e por outra instância da aplicação que
/// esteja preparando o mesmo banco.
/// </summary>
public sealed class EsperaNaPreparacaoDoBancoOptions
{
    public const string SectionName = "UniPlus:Migrations";

    internal static readonly TimeSpan MaximoPorTabelaEmUso = TimeSpan.FromSeconds(5);

    internal static readonly TimeSpan MaximoPorOutraInstancia = TimeSpan.FromMinutes(9);

    /// <summary>
    /// O prazo de cada espera de um script por uma tabela em uso; esgotado, o script é desfeito e tentado de novo. É curto
    /// porque, enquanto o script espera para trocar um gatilho ou uma restrição, as leituras novas da tabela também param.
    /// </summary>
    public TimeSpan EsperaMaximaPorTabelaEmUso { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// O prazo para outra instância terminar de preparar o banco. Fica abaixo do tempo que o ambiente dá para a aplicação subir:
    /// passado ele, a instância é reiniciada sem registrar a causa.
    /// </summary>
    public TimeSpan EsperaMaximaPorOutraInstancia { get; init; } = TimeSpan.FromMinutes(4);

    internal long EsperaPorOutraInstanciaEmMilissegundos => (long)Math.Ceiling(EsperaMaximaPorOutraInstancia.TotalMilliseconds);

    internal long EsperaPorTabelaEmUsoEmMilissegundos => (long)Math.Ceiling(EsperaMaximaPorTabelaEmUso.TotalMilliseconds);

    // Zero desligaria o prazo no banco, e a espera voltaria a não ter fim.
    internal static bool EsperaPorTabelaEmUsoEhValida(EsperaNaPreparacaoDoBancoOptions opcoes) =>
        opcoes.EsperaMaximaPorTabelaEmUso > TimeSpan.Zero && opcoes.EsperaMaximaPorTabelaEmUso <= MaximoPorTabelaEmUso;

    internal static bool EsperaPorOutraInstanciaEhValida(EsperaNaPreparacaoDoBancoOptions opcoes) =>
        opcoes.EsperaMaximaPorOutraInstancia > TimeSpan.Zero && opcoes.EsperaMaximaPorOutraInstancia <= MaximoPorOutraInstancia;
}
