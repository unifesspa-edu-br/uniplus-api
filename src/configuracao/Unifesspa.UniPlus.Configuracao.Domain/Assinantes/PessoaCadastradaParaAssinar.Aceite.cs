namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;

using static RegrasDoCadastroDeAssinantes;

public sealed partial class PessoaCadastradaParaAssinar
{
    /// <summary>
    /// Confirma o aceite da revisão que a pessoa viu, pela conta autenticada. Exige pessoa ativa e aceite pendente,
    /// vincula a conta se ainda não houver e recusa conta diferente da vinculada. Repetir a confirmação já feita é
    /// recusado por falta de pendência. As recusas de situação e de conta se somam; a revisão só é
    /// conferida depois delas.
    /// </summary>
    public Result ConfirmarAceite(string emissor, string codigoDaConta, int revisaoInformada, DateTimeOffset instante)
    {
        if (ContaNaoIdentificada(emissor, codigoDaConta))
            return Result.Failure(Erro(CadastroDeAssinantesErrorCodes.ContaDoAceiteInvalida, "A conta que confirma o aceite não foi identificada."));
        Result recusa = ConferirConfirmacao(emissor, codigoDaConta, revisaoInformada);
        if (recusa.IsFailure) return recusa;
        Aceite = Aceite.ConfirmadoPor(emissor, codigoDaConta, instante);
        VersaoDoCadastro++;
        return Result.Success();
    }

    private Result ConferirConfirmacao(string emissor, string codigoDaConta, int revisaoInformada)
    {
        List<FieldError> recusas = RecusasDoAceite(emissor, codigoDaConta);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        return revisaoInformada == Aceite.RevisaoAtual
            ? Result.Success()
            : Result.Failure(Erro(CadastroDeAssinantesErrorCodes.RevisaoDoAceiteDivergente, "O aceite mudou desde que foi aberto; consulte-o de novo."));
    }

    private List<FieldError> RecusasDoAceite(string emissor, string codigoDaConta) =>
    [
        .. RecusaSe(!Ativa, CadastroDeAssinantesErrorCodes.AceiteDePessoaInativa, "O cadastro está inativo e não aceita confirmação."),
        .. RecusaSe(Aceite.ContaVinculada && !Aceite.VinculadoA(emissor, codigoDaConta), CadastroDeAssinantesErrorCodes.ContaDiferenteDaVinculada, "A conta autenticada não é a vinculada ao cadastro."),
        .. RecusaSe(Aceite.Vigente, CadastroDeAssinantesErrorCodes.AceiteSemPendencia, "Não há aceite pendente de confirmação."),
    ];

    private static bool ContaNaoIdentificada(string emissor, string codigoDaConta) =>
        string.IsNullOrWhiteSpace(emissor) || string.IsNullOrWhiteSpace(codigoDaConta);
}
