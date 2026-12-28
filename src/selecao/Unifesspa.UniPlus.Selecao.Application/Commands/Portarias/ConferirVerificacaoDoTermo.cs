namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

/// <summary>Reconferência agendada de um termo que pode ter ficado sem o resultado da verificação.</summary>
public sealed record ConferirVerificacaoDoTermo(Guid TermoId);
