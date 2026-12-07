namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

public sealed record ConfirmarEnvioDoDocumentoAPublicarCommand(
    Guid ProcessoSeletivoId,
    Guid DocumentoAPublicarId, string? ETag) : ICommand<Result<DocumentoAPublicarDto>>;
