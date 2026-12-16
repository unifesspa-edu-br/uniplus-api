namespace Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record ObterPublicacaoDaOcorrenciaQuery(Guid ProcessoSeletivoId, Guid ProdutoId, Guid ChamadaId, Guid BancaId, int Ciclo)
    : IQuery<Result<IReadOnlyList<AtoDoProcessoDto>>>;

public sealed record ObterPublicacaoConsolidadaQuery(Guid ProcessoSeletivoId, Guid ProdutoId, Guid ChamadaId, int Ciclo)
    : IQuery<Result<IReadOnlyList<AtoDoProcessoDto>>>;
