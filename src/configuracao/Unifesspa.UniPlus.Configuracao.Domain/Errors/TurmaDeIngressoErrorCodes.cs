namespace Unifesspa.UniPlus.Configuracao.Domain.Errors;

public static class TurmaDeIngressoErrorCodes
{
    // Conferências de campo: a ausência usa o código comum de campo obrigatório.
    public const string NumeroForaDoIntervalo = "TurmaDeIngresso.NumeroForaDoIntervalo";
    public const string NomeTamanho = "TurmaDeIngresso.NomeTamanho";
    public const string AnoDeIngressoInvalido = "TurmaDeIngresso.AnoDeIngressoInvalido";
    public const string PeriodoDeIngressoForaDoCalendario = "TurmaDeIngresso.PeriodoDeIngressoForaDoCalendario";
    public const string TotalDeVagasInvalido = "TurmaDeIngresso.TotalDeVagasInvalido";
    public const string CurriculoInvalido = "TurmaDeIngresso.CurriculoInvalido";

    // Conferências que olham as outras turmas da oferta.
    public const string VagasDoAnoAcimaDasAutorizadas = "TurmaDeIngresso.VagasDoAnoAcimaDasAutorizadas";
    public const string NumeroJaEmUsoNoAno = "TurmaDeIngresso.NumeroJaEmUsoNoAno";
    public const string NomeJaEmUsoNoPeriodo = "TurmaDeIngresso.NomeJaEmUsoNoPeriodo";

    public const string NaoEncontrada = "TurmaDeIngresso.NaoEncontrada";
}
