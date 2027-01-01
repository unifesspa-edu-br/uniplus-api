namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>Pede o endereço temporário de leitura do PDF assinado da lista do resultado da chamada.</summary>
public sealed record ObterAcessoAoAssinadoDaListaQuery(ObterListaDaChamadaQuery Lista, Guid ArquivoId, Guid AssinadoId)
    : IQuery<Result<AcessoDocumentoAPublicarDto>>;
