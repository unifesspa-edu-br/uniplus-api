namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para marcar uma sessão da banca. A forma da sessão não vai no pedido: é a que a banca declara no edital da chamada.</summary>
/// <param name="ChamadaId">A chamada das pessoas convocadas.</param>
/// <param name="Inicio">O início da sessão, com fuso.</param>
/// <param name="Termino">O término da sessão, com fuso.</param>
/// <param name="Local">O local; só vai na sessão presencial.</param>
/// <param name="Participantes">As pessoas da sessão, de 1 a 100, sem repetir; na videoconferência, uma só.</param>
public sealed record AgendarSessaoDaBancaRequest(
    [property: ObrigatorioNoContrato] Guid? ChamadaId,
    [property: ObrigatorioNoContrato] DateTimeOffset? Inicio,
    [property: ObrigatorioNoContrato] DateTimeOffset? Termino,
    string? Local,
    [property: ObrigatorioNoContrato] IReadOnlyList<ParticipanteDaSessaoRequest?>? Participantes);
