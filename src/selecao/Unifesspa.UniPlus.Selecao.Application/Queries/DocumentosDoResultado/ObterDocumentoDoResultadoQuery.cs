namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>Um documento do resultado de um item do edital e a situação da geração dele.</summary>
/// <param name="Item">O item em que o acesso foi decidido.</param>
public sealed record ObterDocumentoDoResultadoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DocumentoId)
    : IQuery<Result<DocumentoDoResultadoDto>>;
