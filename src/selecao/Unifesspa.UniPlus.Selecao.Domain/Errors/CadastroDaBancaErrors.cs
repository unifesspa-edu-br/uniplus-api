namespace Unifesspa.UniPlus.Selecao.Domain.Errors;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class CadastroDaBancaErrors
{
    public static DomainError NomeObrigatorio() => new(CadastroDaBancaErrorCodes.NomeObrigatorio, "Informe o nome da banca.");

    public static DomainError NomeAcimaDoLimite() => new(CadastroDaBancaErrorCodes.NomeAcimaDoLimite,
        $"O nome da banca aceita até {CadastroDaBanca.MaximoDeCaracteresDoNome} caracteres.");

    public static DomainError LocalAcimaDoLimite() => new(CadastroDaBancaErrorCodes.LocalAcimaDoLimite,
        $"O local de trabalho da banca aceita até {CadastroDaBanca.MaximoDeCaracteresDoLocal} caracteres.");

    public static DomainError PeriodoSemInicioOuTermino() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "Informe o início e o término do período de trabalho.");

    public static DomainError PeriodoComTerminoAntesDoInicio() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "O término do período de trabalho deve ser depois do início.");

    public static DomainError PeriodoComChamadaInvalida() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "O número da chamada do período de trabalho começa em 1.");

    public static DomainError PeriodosDeTrabalhoSobrepostos() => new(CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos,
        "O período de trabalho coincide em parte com outro da mesma banca.");

    public static DomainError DuracaoDaEntrevistaInvalida() => new(CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida,
        "Informe a duração da entrevista em minutos, a partir de 1.");

    public static DomainError BancaEncerrada() => new(CadastroDaBancaErrorCodes.BancaEncerrada, "A banca foi encerrada e não aceita mais mudança.");
}
