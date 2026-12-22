namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O estado em que a pessoa viu um formulário de uma convocação. Toda gravação avança a revisão da inscrição, então uma
/// alteração feita em outra convocação ou na própria inscrição também muda este estado.
/// </summary>
public sealed record RevisaoDoPreenchimentoDaConvocacao(Guid InscricaoId, int Revisao, Guid ConvocacaoId, string FormularioCodigo)
{
    public string ETag => $"\"{InscricaoId}:{Revisao}:{ConvocacaoId}:{FormularioCodigo}\"";

    /// <summary>Confere o que a pessoa viu contra o estado atual; nulo quando a gravação pode prosseguir.</summary>
    public DomainError? Conferir(PrecondicaoIfMatch precondicao)
    {
        ArgumentNullException.ThrowIfNull(precondicao);

        if (!precondicao.Presente)
        {
            return new DomainError(InscricaoErrorCodes.PrecondicaoRequerida, "Recarregue o formulário e tente de novo.");
        }

        return precondicao.Casa(ETag)
            ? null
            : new DomainError(InscricaoErrorCodes.PrecondicaoFalhou,
                "Recarregue o formulário para ver a versão atual e refaça a alteração.");
    }
}
