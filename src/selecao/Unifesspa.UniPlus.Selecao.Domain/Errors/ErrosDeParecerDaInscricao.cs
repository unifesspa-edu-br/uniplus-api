namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;

public static class ErrosDeParecerDaInscricao
{
    public static readonly DomainError FaseAnteriorNaoConcluida = new(
        ParecerDaInscricaoErrorCodes.FaseAnteriorNaoConcluida,
        "A fase anterior ainda não foi concluída; o parecer só pode ser registrado depois dela.");

    public static readonly DomainError InscricaoNaoDisponivel = new(
        ParecerDaInscricaoErrorCodes.InscricaoNaoDisponivel, "A inscrição não está disponível para este parecer.");

    public static readonly DomainError ResultadoJaPublicado = new(
        ParecerDaInscricaoErrorCodes.ResultadoJaPublicado, "O resultado desta etapa já foi publicado e não aceita novo parecer.");

    public static Result<DateTimeOffset> ConverterInicioPorRegistro(Result<DateTimeOffset> resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        return resultado.IsSuccess ? resultado : Result<DateTimeOffset>.Failure(FaseAnteriorNaoConcluida);
    }
}
