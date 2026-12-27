namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;

/// <summary>O endereço temporário de um arquivo do documento do resultado, que traz dados das inscrições.</summary>
/// <param name="Item">O item em que o acesso ao documento foi decidido. Abrir o arquivo exige ainda as permissões de consultar os dados.</param>
/// <param name="ArquivoId">O arquivo, na lista do documento.</param>
public sealed record ObterAcessoAoArquivoDoResultadoQuery(Guid ProcessoSeletivoId, ItemDaClassificacao Item, Guid DocumentoId, Guid ArquivoId)
    : IQuery<Result<AcessoDocumentoAPublicarDto>>;
