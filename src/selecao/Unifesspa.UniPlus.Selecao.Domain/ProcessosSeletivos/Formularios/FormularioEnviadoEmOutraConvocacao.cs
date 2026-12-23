namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O formulário já enviado só se envia de novo pela convocação que o enviou. Antes do primeiro envio, qualquer convocação que
/// peça o formulário o envia.
/// </summary>
public static class FormularioEnviadoEmOutraConvocacao
{
    /// <param name="convocacaoId">A convocação pela qual se quer enviar.</param>
    /// <param name="formularioCodigo">O formulário.</param>
    /// <param name="situacoes">Em que ponto está cada formulário que a inscrição já preencheu para alguma convocação.</param>
    /// <returns>Por que o envio não é aceito; nulo quando é.</returns>
    public static DomainError? RecusaDoEnvio(
        Guid convocacaoId, string formularioCodigo, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes)
    {
        ArgumentNullException.ThrowIfNull(situacoes);

        return ArquivoEnviadoEmOutraConvocacao.SoOutraEnviou(convocacaoId, formularioCodigo, situacoes)
            ? new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao,
                "Este formulário foi enviado em outra convocação sua. Nesta convocação, não é possível enviá-lo de novo.")
            : null;
    }
}
