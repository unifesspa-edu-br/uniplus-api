namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>O recibo do envio ou do reenvio de um formulário da convocação, sem repetir o conteúdo do comprovante.</summary>
/// <param name="ConvocacaoId">A convocação para a qual o formulário foi enviado.</param>
/// <param name="FormularioCodigo">O formulário enviado.</param>
/// <param name="NumeroInscricao">O número da inscrição.</param>
/// <param name="NumeroDoComprovante">A posição do comprovante emitido entre os deste formulário nesta convocação, a partir de 1.</param>
/// <param name="Instante">O instante do envio.</param>
public sealed record ReciboDaConvocacaoDto(
    Guid ConvocacaoId, string FormularioCodigo, string NumeroInscricao, int NumeroDoComprovante, DateTimeOffset Instante);
