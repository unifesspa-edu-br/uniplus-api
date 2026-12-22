namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quando a pessoa tenta guardar o rascunho, diante do prazo de envio do formulário.</summary>
/// <param name="Prazo">O prazo de envio do formulário para a convocação.</param>
/// <param name="Agora">O instante da tentativa.</param>
/// <param name="Fuso">O fuso em que o prazo se escreve para a pessoa.</param>
public sealed record MomentoDoRascunho(JanelaDeTempo Prazo, DateTimeOffset Agora, TimeZoneInfo Fuso);
