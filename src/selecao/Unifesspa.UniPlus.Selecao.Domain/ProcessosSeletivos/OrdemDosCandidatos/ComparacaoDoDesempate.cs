namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma comparação que um critério de desempate faz entre pessoas empatadas.</summary>
/// <param name="Valor">O valor comparado, em que o maior vem primeiro; nulo quando falta o dado da pessoa.</param>
internal sealed record ComparacaoDoDesempate(CriterioDesempate Criterio, string? AreaDoEnem, Func<CandidatoNaOferta, decimal?> Valor);
