namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Termos;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

public sealed record AceitarTermoDeConfidencialidadeNoUsoCommand(Guid VersaoId) : ICommand<Result<AceiteDoTermoNoUsoDto>>;
