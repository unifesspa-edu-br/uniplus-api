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

    public static DomainError PeriodoSemChamada() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "Informe o número da chamada do período de trabalho.");

    public static DomainError PeriodoComChamadaEmFaseSemChamadas() => new(CadastroDaBancaErrorCodes.PeriodoDeTrabalhoInvalido,
        "A fase não é organizada em chamadas. Retire o número da chamada do período de trabalho.");

    public static DomainError PeriodosDeTrabalhoSobrepostos() => new(CadastroDaBancaErrorCodes.PeriodosDeTrabalhoSobrepostos,
        "O período de trabalho coincide em parte com outro da mesma banca.");

    public static DomainError IntegranteComHorarioCoincidente() => new(CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente,
        "Há pessoa que atua nesta banca e em outra da mesma análise. As duas precisam ter períodos de trabalho, e eles não podem coincidir "
        + "enquanto ela atuar em ambas.");

    public static DomainError DuracaoDaEntrevistaInvalida() => new(CadastroDaBancaErrorCodes.DuracaoDaEntrevistaInvalida,
        "Informe a duração da entrevista em minutos, a partir de 1.");

    public static DomainError ToleranciaDeAtrasoDaPessoaCandidataInvalida() => new(CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida,
        "Informe a tolerância de atraso da pessoa candidata em minutos, a partir de zero, ou deixe em branco.");

    public static DomainError ToleranciaDeAtrasoDaBancaInvalida() => new(CadastroDaBancaErrorCodes.ToleranciaDeAtrasoInvalida,
        "Informe a tolerância de atraso da banca em minutos, a partir de zero, ou deixe em branco.");

    public static DomainError AntecedenciaMinimaDeAvisoInvalida() => new(CadastroDaBancaErrorCodes.AntecedenciaMinimaDeAvisoInvalida,
        "Informe a antecedência mínima do aviso em horas, a partir de zero, ou deixe em branco.");

    public static DomainError BancaEncerrada() => new(CadastroDaBancaErrorCodes.BancaEncerrada, "A banca foi encerrada e não aceita mais mudança.");

    public static DomainError AnaliseNaoAceitaOutraBanca() => new(CadastroDaBancaErrorCodes.AnaliseNaoAceitaOutraBanca,
        "A importação das notas do INEP é feita só pela banca que o edital declara.");

    public static DomainError AnaliseSemEntrevista() => new(CadastroDaBancaErrorCodes.AnaliseSemEntrevista,
        "O edital não declara entrevista para esta análise.");

    /// <param name="pessoasSemResultado">Quantas pessoas a banca recebeu e ainda não têm o resultado dela.</param>
    public static DomainError BancaComPendencias(int pessoasSemResultado) => new(CadastroDaBancaErrorCodes.BancaComPendencias,
        pessoasSemResultado == 1 ? "A banca ainda tem 1 pessoa sem resultado." : $"A banca ainda tem {pessoasSemResultado} pessoas sem resultado.");

    public static DomainError RevisaoNaoInformada() => new(CadastroDaBancaErrorCodes.RevisaoNaoInformada, "Recarregue a página e tente de novo.");

    public static DomainError Desatualizado() => new(CadastroDaBancaErrorCodes.Desatualizado,
        "Outra pessoa mudou estes dados depois que você abriu a página. Recarregue a página antes de mudar.");
}
