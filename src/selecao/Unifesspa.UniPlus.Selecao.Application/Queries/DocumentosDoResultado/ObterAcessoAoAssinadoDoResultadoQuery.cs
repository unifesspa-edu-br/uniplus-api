namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O endereço temporário de um PDF assinado do documento do resultado, que traz dados das inscrições.</summary>
/// <param name="Item">O item em que o acesso ao documento foi decidido. Abrir o arquivo exige ainda as permissões de consultar os dados.</param>
/// <param name="ArquivoId">O PDF gerado, na lista do documento.</param>
/// <param name="AssinadoId">O envio do mesmo PDF com as assinaturas.</param>
public sealed record ObterAcessoAoAssinadoDoResultadoQuery(
    Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DocumentoId, Guid ArquivoId, Guid AssinadoId)
    : IQuery<Result<AcessoDocumentoAPublicarDto>>;
