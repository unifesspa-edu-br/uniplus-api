namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.AceitesPendentes;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record ListarAceitesPendentesQuery : IQuery<Result<IReadOnlyList<AceitePendenteDto>>>;
