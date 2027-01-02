namespace Unifesspa.UniPlus.Verificador.Autoria;

using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Interrompe a leitura em fluxo no ponto em que a recusa é descoberta. Não sai de <see cref="RegravacaoDoPacote"/>, que a
/// devolve como causa.
/// </summary>
internal sealed class AutoriaNaoRetiradaException(CausaDaAutoriaNaoRetirada causa)
    : Exception("Os dados de autoria não puderam ser retirados do arquivo.")
{
    public CausaDaAutoriaNaoRetirada Causa { get; } = causa;

    /// <exception cref="AutoriaNaoRetiradaException">Quando a condição não é cumprida.</exception>
    public static void Exigir([DoesNotReturnIf(false)] bool condicao, CausaDaAutoriaNaoRetirada causa)
    {
        if (!condicao)
        {
            throw new AutoriaNaoRetiradaException(causa);
        }
    }
}
