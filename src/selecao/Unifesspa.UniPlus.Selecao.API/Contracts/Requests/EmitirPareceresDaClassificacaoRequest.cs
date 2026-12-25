namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Pedido de parecer sobre a classificação de uma ou mais inscrições. O resultado de cada uma vem do cálculo e não se informa.</summary>
/// <param name="CalculoId">O cálculo da classificação que a banca consultou.</param>
/// <param name="MotivoId">O motivo do parecer, um dos que o edital escolheu para a classificação nesta fase ou etapa.</param>
/// <param name="InscricaoIds">De 1 a 1.000 inscrições, sem repetição, que recebem o mesmo parecer.</param>
/// <param name="ItensDescumpridos">Os itens do edital descumpridos, opcionais e só no parecer desfavorável; cada um tem de 1 a 20 caracteres, numa só linha, sem repetir.</param>
/// <param name="TextoComplementar">Texto opcional, só no parecer desfavorável.</param>
public sealed record EmitirPareceresDaClassificacaoRequest(
    [property: ObrigatorioNoContrato] Guid CalculoId,
    [property: ObrigatorioNoContrato] Guid MotivoId,
    [property: ObrigatorioNoContrato] IReadOnlyList<Guid>? InscricaoIds,
    IReadOnlyList<string?>? ItensDescumpridos = null,
    string? TextoComplementar = null)
{
    // O texto complementar é dado protegido: a impressão padrão do registro o levaria aos registros de execução.
    public override string ToString() => nameof(EmitirPareceresDaClassificacaoRequest);
}
