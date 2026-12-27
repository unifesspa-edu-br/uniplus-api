namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Confirma que o PDF assinado chegou ao armazenamento e pede a verificação dele.</summary>
/// <param name="Item">O item do edital com que a permissão foi decidida.</param>
public sealed record ConfirmarEnvioDoAssinadoCommand(
    Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DocumentoId, Guid ArquivoId, Guid AssinadoId, string? ETag)
    : ICommand<Result<AssinadoDoResultadoDto>>;
