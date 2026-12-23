namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosAPublicar;

using DTOs;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;

/// <summary>Confirma que o arquivo foi enviado ao armazenamento e pede a verificação dele.</summary>
/// <param name="FaseId">A fase da rota, que só alcança o que foi enviado para ela; nula na rota da unidade dona do processo.</param>
public sealed record ConfirmarEnvioDoDocumentoAPublicarCommand(
    Guid ProcessoSeletivoId,
    Guid DocumentoAPublicarId, string? ETag, Guid? FaseId) : ICommand<Result<DocumentoAPublicarDto>>;
