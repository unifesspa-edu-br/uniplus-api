namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <summary>O endereço temporário de um arquivo da lista do resultado da chamada, que traz dados das inscrições.</summary>
/// <param name="FaseId">A fase da rota, que tem de ser a vigente que conduz o resultado da chamada.</param>
/// <param name="DocumentoId">O documento da lista do resultado da chamada.</param>
/// <param name="ArquivoId">O arquivo, na lista do documento.</param>
public sealed record ObterAcessoAoArquivoDaListaDaChamadaQuery(
    Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId, Guid ProdutoId, Guid DocumentoId, Guid ArquivoId)
    : IQuery<Result<AcessoDocumentoAPublicarDto>>;
