namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os arquivos de um formulário já enviado só se alteram pela convocação que o enviou. Antes do primeiro envio, qualquer
/// convocação que peça o formulário os altera.
/// </summary>
public static class ArquivoEnviadoEmOutraConvocacao
{
    /// <param name="convocacaoId">A convocação pela qual se quer alterar o arquivo.</param>
    /// <param name="formularioCodigo">O formulário do arquivo.</param>
    /// <param name="situacoes">Em que ponto está cada formulário que a inscrição já preencheu para alguma convocação.</param>
    /// <returns>Por que a alteração não é aceita; nulo quando é.</returns>
    public static DomainError? RecusaDaAlteracao(
        Guid convocacaoId, string formularioCodigo, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes)
    {
        ArgumentNullException.ThrowIfNull(situacoes);

        return SoOutraEnviou(convocacaoId, formularioCodigo, situacoes)
            ? new DomainError(
                PreenchimentoDaConvocacaoErrorCodes.EnviadoEmOutraConvocacao,
                "Este formulário foi enviado em outra convocação sua. Nesta convocação, não é possível acrescentar nem remover os arquivos dele.")
            : null;
    }

    internal static bool SoOutraEnviou(
        Guid convocacaoId, string formularioCodigo, IReadOnlyCollection<SituacaoDoPreenchimentoDaConvocacao> situacoes)
    {
        SituacaoDoPreenchimentoDaConvocacao[] envios =
            [.. situacoes.Where(s => s.FormularioCodigo == formularioCodigo && s.Situacao == SituacaoDoPreenchimento.Enviado)];
        return envios.Length > 0 && envios.All(s => s.ConvocacaoId != convocacaoId);
    }
}
