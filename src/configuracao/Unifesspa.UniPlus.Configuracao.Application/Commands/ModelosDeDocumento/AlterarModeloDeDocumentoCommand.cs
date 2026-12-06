namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record AlterarModeloDeDocumentoCommand(Guid Id, string? Nome, string? Descricao, Guid? TipoDeDocumentoId) : ICommand<Result>;
