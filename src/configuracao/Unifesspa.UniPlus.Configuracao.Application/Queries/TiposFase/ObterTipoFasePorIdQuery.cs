namespace Unifesspa.UniPlus.Configuracao.Application.Queries.TiposFase;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ObterTipoFasePorIdQuery(Guid Id) : IQuery<Result<TipoFaseDto>>;
