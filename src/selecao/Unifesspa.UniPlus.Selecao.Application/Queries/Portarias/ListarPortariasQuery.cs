namespace Unifesspa.UniPlus.Selecao.Application.Queries.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

/// <param name="AnaliseId">Só as portarias que se aplicam à análise; nulo não filtra.</param>
public sealed record ListarPortariasQuery(Guid ProcessoId, Guid? AnaliseId) : IQuery<Result<IReadOnlyList<PortariaNaListaDto>>>;
