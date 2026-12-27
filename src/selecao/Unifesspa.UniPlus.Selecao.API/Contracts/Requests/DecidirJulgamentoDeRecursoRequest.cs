namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Decisão de um julgamento de recurso. O sentido não se informa: é o apurado na votação.</summary>
/// <param name="PropostaId">A proposta sobre a qual se decide.</param>
/// <param name="MotivoId">O motivo no cadastro, entre os do edital.</param>
/// <param name="Justificativa">A justificativa de quem decide.</param>
/// <param name="ItensDoEdital">
/// Os itens do edital descumpridos, como «3.8»; ausente ou vazia quando nenhum é citado. Não são admitidos na decisão favorável.
/// </param>
public sealed record DecidirJulgamentoDeRecursoRequest(
    [property: ObrigatorioNoContrato] Guid? PropostaId,
    [property: ObrigatorioNoContrato] Guid? MotivoId,
    [property: ObrigatorioNoContrato] string? Justificativa,
    IReadOnlyList<string>? ItensDoEdital = null)
{
    // O motivo tem sentido, e a justificativa e os itens são dado protegido: nenhum deles pode chegar aos logs.
    public override string ToString() => nameof(DecidirJulgamentoDeRecursoRequest);
}
