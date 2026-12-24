namespace Unifesspa.UniPlus.Selecao.Application.Queries.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;

/// <summary>A conferência do resultado preliminar de uma chamada (`GET .../produtos/{produtoId}/resultado-preliminar`).</summary>
public sealed record ObterResultadoPreliminarDaChamadaQuery(Guid ProcessoSeletivoId, Guid FaseId, Guid ChamadaId, Guid ProdutoId)
    : IQuery<Result<ConferenciaDoResultadoPreliminarDto>>;
