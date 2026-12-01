namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDaInscricao;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record EncerrarPrazosVencidosCommand : ICommand<Result<int>>;
