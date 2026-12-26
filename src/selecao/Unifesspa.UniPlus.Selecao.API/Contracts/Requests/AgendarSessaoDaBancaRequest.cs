namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para marcar uma sessão da banca. A forma da sessão não vai no pedido: é a que a banca declara no edital da chamada.</summary>
/// <param name="ChamadaId">A chamada das pessoas convocadas.</param>
/// <param name="Inicio">O início da sessão, com fuso.</param>
/// <param name="Termino">O término da sessão, com fuso.</param>
/// <param name="Local">O local da sessão presencial; sem ele, vale o do cadastro da banca e, sem este, o do edital. Não vai na videoconferência.</param>
/// <param name="Participantes">As pessoas da sessão, de 1 a 100, sem repetir; na videoconferência, uma só.</param>
/// <param name="MotivoDaRemarcacao">Por que se remarca quem já tem presença registrada, com até 500 caracteres. Obrigatório só quando o pedido remarca essa pessoa; fora disso, é recusado.</param>
public sealed record AgendarSessaoDaBancaRequest(
    [property: ObrigatorioNoContrato] Guid? ChamadaId,
    [property: ObrigatorioNoContrato] DateTimeOffset? Inicio,
    [property: ObrigatorioNoContrato] DateTimeOffset? Termino,
    string? Local,
    [property: ObrigatorioNoContrato] IReadOnlyList<ParticipanteDaSessaoRequest?>? Participantes,
    string? MotivoDaRemarcacao = null);
