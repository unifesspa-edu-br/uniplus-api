namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Decisão de um julgamento de recurso.</summary>
/// <param name="PropostaId">A proposta sobre a qual se decide.</param>
/// <param name="Justificativa">A justificativa de quem decide.</param>
/// <param name="MotivoId">O motivo no cadastro, entre os do edital; ausente só ao negar o recurso contra a falta de envio.</param>
/// <param name="ItensDoEdital">
/// Os itens do edital descumpridos, como «3.8»; ausente ou vazia quando nenhum é citado. Não são admitidos na decisão favorável.
/// </param>
/// <param name="Sentido">O sentido da decisão, quando informado.</param>
public sealed record DecidirJulgamentoDeRecursoRequest(
    [property: ObrigatorioNoContrato] Guid? PropostaId,
    [property: ObrigatorioNoContrato] string? Justificativa,
    Guid? MotivoId = null,
    IReadOnlyList<string>? ItensDoEdital = null,
    [property: AceitaCodigosDe<SentidoDoMotivo>] string? Sentido = null)
{
    // O motivo tem sentido, e a justificativa e os itens são dado protegido: nenhum deles pode chegar aos logs.
    public override string ToString() => nameof(DecidirJulgamentoDeRecursoRequest);
}
