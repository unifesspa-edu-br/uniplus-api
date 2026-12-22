namespace Unifesspa.UniPlus.Ingresso.Domain.Errors;

/// <summary>Códigos de erro de domínio da chamada.</summary>
public static class ChamadaErrorCodes
{
    public const string PeriodoInvalido = "Chamada.PeriodoInvalido";
    public const string NumeroInvalido = "Chamada.NumeroInvalido";
    public const string ListaVazia = "Chamada.ListaVazia";
    public const string FaseSemChamadas = "Chamada.FaseSemChamadas";
    public const string NumeroJaUsado = "Chamada.NumeroJaUsado";
    public const string FormularioSemPrazo = "Chamada.FormularioSemPrazo";
    public const string NaoEncontrada = "Chamada.NaoEncontrada";
    public const string EnvioEncerrado = "Chamada.EnvioEncerrado";
    public const string NovoFimInvalido = "Chamada.NovoFimInvalido";
    public const string MotivoDaProrrogacaoInvalido = "Chamada.MotivoDaProrrogacaoInvalido";
}
