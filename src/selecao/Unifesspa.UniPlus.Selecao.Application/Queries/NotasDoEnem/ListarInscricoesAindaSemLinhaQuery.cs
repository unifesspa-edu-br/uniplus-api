namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ListarInscricoesAindaSemLinhaQuery(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, string Edicao, string? AfterSortKey, Guid? DepoisDoId,
    int Limite, PaginationDirection Direcao, bool IncluirTotal) : IQuery<Result<ListarInscricoesAindaSemLinhaResult>>;
