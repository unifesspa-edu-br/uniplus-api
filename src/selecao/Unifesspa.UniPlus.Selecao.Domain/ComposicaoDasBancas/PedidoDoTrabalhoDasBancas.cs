namespace Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;

/// <summary>De que bancas de uma análise se quer saber quando trabalham.</summary>
/// <param name="ProcessoSeletivoId">O processo seletivo a que a análise pertence.</param>
/// <param name="PrimeiraBancaDaAnaliseId">A primeira banca que o edital declara para a análise, que a identifica.</param>
/// <param name="NumeroDaChamada">A chamada em que as bancas trabalham; nulo só em fase sem chamadas.</param>
/// <param name="BancaIds">As bancas de que se quer saber.</param>
public sealed record PedidoDoTrabalhoDasBancas(
    Guid ProcessoSeletivoId,
    Guid PrimeiraBancaDaAnaliseId,
    int? NumeroDaChamada,
    IReadOnlyCollection<Guid> BancaIds);
