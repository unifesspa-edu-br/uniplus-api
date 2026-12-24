namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O modo de distribuição das pessoas entre as bancas que a unidade define para uma análise.</summary>
/// <param name="FormaDeEncaminhamento">O modo: automático ou manual.</param>
public sealed record PedidoDeFormaDeEncaminhamento(
    [property: AceitaCodigosDe<FormaDeEncaminhamento>] string? FormaDeEncaminhamento);
