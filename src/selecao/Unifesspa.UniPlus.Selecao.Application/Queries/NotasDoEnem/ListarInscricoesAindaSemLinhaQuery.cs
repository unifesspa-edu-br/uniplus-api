namespace Unifesspa.UniPlus.Selecao.Application.Queries.NotasDoEnem;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <param name="AtoAutorizado">O ato da banca em que o acesso foi decidido: dá a versão autorizada e o contexto da banca em que a leitura é registrada.</param>
public sealed record ListarInscricoesAindaSemLinhaQuery(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, string Edicao, AtoAutorizadoDaBanca AtoAutorizado, string? AfterSortKey, Guid? AfterId,
    int Limit, PaginationDirection Direction, bool IncluirTotal) : IQuery<Result<ListarInscricoesAindaSemLinhaResult>>;
