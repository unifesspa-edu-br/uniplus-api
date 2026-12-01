namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

public sealed record EncerrarPrazoDoPreenchimentoCommand(Guid PreenchimentoId, DateTimeOffset Fim);
