namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Uma convocação e as bancas já calculadas para ela; sem banca, a convocação não vai a nenhuma.</summary>
public sealed record ConvocacaoComBancas(ConvocacaoDaChamada Convocacao, IReadOnlyList<Guid> Bancas);
