namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;

/// <summary>
/// Em que chamadas o processo recebe manifestação de interesse (UNI-REQ-0503): só na 1ª quando a pessoa manifesta uma
/// vez, em qualquer uma quando confirma a cada chamada.
/// </summary>
public static class ChamadaDaManifestacao
{
    private const int PrimeiraChamada = 1;

    /// <returns>A recusa da chamada que a declaração não admite, ou nulo quando ela é admitida.</returns>
    public static DomainError? Conferir(ManifestacaoDeInteresse declaracao, NumeroDaChamada numero)
    {
        ArgumentNullException.ThrowIfNull(numero);

        return declaracao switch
        {
            ManifestacaoDeInteresse.ConfirmaACadaChamada => null,
            ManifestacaoDeInteresse.UmaVez when numero.Valor == PrimeiraChamada => null,
            ManifestacaoDeInteresse.UmaVez => new DomainError(
                ManifestacaoDeInteresseErrorCodes.ChamadaNaoAdmitida,
                "Neste processo seletivo a pessoa manifesta interesse uma só vez, na 1ª chamada. Defina o prazo na 1ª chamada."),
            _ => throw new ArgumentOutOfRangeException(nameof(declaracao)),
        };
    }
}
