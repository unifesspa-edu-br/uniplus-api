namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O primeiro comprovante de um formulário de uma convocação.</summary>
public sealed record PrimeiroEnvioDaConvocacao(Guid ConvocacaoId, string FormularioCodigo, DateTimeOffset Instante);
