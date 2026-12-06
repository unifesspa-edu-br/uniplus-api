namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record InativarModeloDeDocumentoCommand(Guid Id) : ICommand<Result>;
