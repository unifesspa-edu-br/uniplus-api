namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido para alterar uma sessão da banca. O início e o término são sempre enviados, mesmo quando não mudam.</summary>
/// <param name="Inicio">O início da sessão, com fuso.</param>
/// <param name="Termino">O término da sessão, com fuso.</param>
/// <param name="Local">O local; só vai na sessão presencial, e só para mudar: com nulo, a sessão mantém o que tem.</param>
/// <param name="MotivoDaRemarcacao">Por que se remarca quem já tem presença registrada, com até 500 caracteres. Obrigatório só quando o pedido remarca essa pessoa; fora disso, é recusado.</param>
public sealed record AlterarSessaoDaBancaRequest(
    [property: ObrigatorioNoContrato] DateTimeOffset? Inicio,
    [property: ObrigatorioNoContrato] DateTimeOffset? Termino,
    string? Local,
    string? MotivoDaRemarcacao = null);
