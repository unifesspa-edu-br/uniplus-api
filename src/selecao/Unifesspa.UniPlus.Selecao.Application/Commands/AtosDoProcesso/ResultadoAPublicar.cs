namespace Unifesspa.UniPlus.Selecao.Application.Commands.AtosDoProcesso;

/// <summary>A avaliação cujo resultado o ato publica e o parecer que o sustenta.</summary>
internal sealed record ResultadoAPublicar(Guid AvaliacaoId, Guid? ParecerId, Guid? PresencaId = null);
