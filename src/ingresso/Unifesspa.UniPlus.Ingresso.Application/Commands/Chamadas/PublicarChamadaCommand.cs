namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Publica a chamada de uma fase com os convocados da proposta que foi consultada, junto com o ato de convocação.</summary>
public sealed record PublicarChamadaCommand(
    Guid ProcessoSeletivoId,
    Guid FaseId,
    int Numero,
    DateTimeOffset InicioDoEnvio,
    DateTimeOffset FimDoEnvio,
    string? ResumoDaProposta,
    AtoInformadoNaChamada Ato) : ICommand<Result<ChamadaPublicadaDto>>;
