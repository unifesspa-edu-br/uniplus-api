namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Inicia o envio de um PDF do documento do resultado com as assinaturas.</summary>
/// <param name="Item">O item do edital com que a permissão foi decidida.</param>
public sealed record IniciarEnvioDoAssinadoCommand(Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DocumentoId, Guid ArquivoId)
    : ICommand<Result<IniciarEnvioDoAssinadoDto>>;
