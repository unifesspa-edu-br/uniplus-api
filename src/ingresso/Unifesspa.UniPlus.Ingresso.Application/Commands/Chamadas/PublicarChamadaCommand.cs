namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Publica a chamada de uma fase com a lista de quem foi convocado.</summary>
public sealed record PublicarChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    int Numero,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    IReadOnlyList<ConvocadoInformado> Convocados) : ICommand<Result<ChamadaPublicadaDto>>;
