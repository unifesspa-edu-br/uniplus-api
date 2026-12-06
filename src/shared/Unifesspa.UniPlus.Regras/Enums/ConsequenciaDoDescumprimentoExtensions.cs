namespace Unifesspa.UniPlus.Regras.Enums;

public static class ConsequenciaDoDescumprimentoExtensions
{
    public static bool MudaOResultado(this ConsequenciaDoDescumprimento consequencia) =>
        consequencia != ConsequenciaDoDescumprimento.SemEfeitoNoResultado;
}
