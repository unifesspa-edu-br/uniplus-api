namespace Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosAPublicar;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ListarAnexosDoEditalQuery(Guid ProcessoSeletivoId) : IQuery<Result<AnexosDoEditalResult>>;
