namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Adia o fim do envio de uma chamada publicada.</summary>
public sealed record ProrrogarChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    Guid ChamadaId,
    DateTimeOffset FimDoEnvio,
    string? Motivo) : ICommand<Result<ChamadaProrrogadaDto>>;
