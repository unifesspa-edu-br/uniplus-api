namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Pedido de parecer sobre inscrições na homologação.</summary>
public sealed record DecidirHomologacaoDasInscricoesRequest(
    [property: ObrigatorioNoContrato, AceitaCodigosDe<ResultadoDaDecisaoDaHomologacao>] string? Resultado,
    [property: ObrigatorioNoContrato] Guid MotivoId,
    [property: ObrigatorioNoContrato] IReadOnlyList<Guid>? InscricaoIds,
    string? TextoComplementar = null)
{
    // O texto complementar é dado protegido: a impressão padrão do registro o levaria aos registros de execução.
    public override string ToString() => nameof(DecidirHomologacaoDasInscricoesRequest);
}
