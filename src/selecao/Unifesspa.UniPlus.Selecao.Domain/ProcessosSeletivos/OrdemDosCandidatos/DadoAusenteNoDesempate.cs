namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OrdemDosCandidatos;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O dado que falta a uma pessoa empatada para o critério de desempate compará-la.</summary>
/// <param name="AreaDoEnem">A área cuja nota falta; nula nos critérios que não comparam área.</param>
public sealed record DadoAusenteNoDesempate(Guid InscricaoId, int OrdemDoCriterio, ReferenciaRegra Regra, string? AreaDoEnem);
