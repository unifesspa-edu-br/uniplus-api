namespace Unifesspa.UniPlus.Selecao.Application.Commands.Portarias;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public sealed record IniciarEnvioDoTermoCommand(Guid ProcessoId, Guid PortariaId, long TamanhoBytes) : ICommand<Result<EnvioDoTermoDto>>;
