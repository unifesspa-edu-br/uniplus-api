namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosDeDocumento;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record CadastrarModeloDeDocumentoCommand(string? Nome, string? Descricao, Guid? TipoDeDocumentoId) : ICommand<Result<Guid>>;
