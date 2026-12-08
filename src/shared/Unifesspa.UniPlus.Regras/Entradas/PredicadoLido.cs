namespace Unifesspa.UniPlus.Regras.Entradas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>O predicado completo, o disponível para conferência e as recusas da leitura.</summary>
public sealed record PredicadoLido(PredicadoDnf? Completo, PredicadoDnf? ParaAConferencia, IReadOnlyList<FieldError> Recusas);
