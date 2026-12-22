namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

internal static class VersoesDoEnvelope
{
    internal const string Versao0059 = "0.0.59";
    internal const string Versao0060 = "0.0.60";
    internal const string Versao0061 = "0.0.61";
    internal const string Versao0062 = "0.0.62";
    internal const string Versao0063 = "0.0.63";
    internal const string Versao0064 = "0.0.64";

    internal const string Versao0065 = "0.0.65";
    internal const string Versao0066 = "0.0.66";

    internal static readonly string[] Reconhecidas = [Versao0059, Versao0060, Versao0061, Versao0062, Versao0063, Versao0064, Versao0065, Versao0066];

    internal static bool GuardaAsDeclaracoesDaVersao0060(string versao) => versao switch
    {
        Versao0059 => false,
        Versao0060 or Versao0061 or Versao0062 or Versao0063 or Versao0064 or Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };
    internal static bool AceitaOrdemDeclaradaDosFormularios(string versao) => versao switch
    {
        Versao0059 or Versao0060 => false,
        Versao0061 or Versao0062 or Versao0063 or Versao0064 or Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static bool DeclaraPublicoDasEtapasEModalidadesDasBancas(string versao) => versao switch
    {
        Versao0059 or Versao0060 or Versao0061 => false,
        Versao0062 or Versao0063 or Versao0064 or Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };
    internal static bool GuardaOsAssinantesDaFase(string versao) => versao switch
    {
        Versao0059 or Versao0060 or Versao0061 or Versao0062 => false,
        Versao0063 or Versao0064 or Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static bool GuardaACoberturaDoCalendario(string versao) => versao switch
    {
        Versao0059 or Versao0060 or Versao0061 or Versao0062 or Versao0063 => false,
        Versao0064 or Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static bool GuardaOPreenchimentoDasVagas(string versao) => versao switch
    {
        Versao0059 or Versao0060 or Versao0061 or Versao0062 or Versao0063 or Versao0064 => false,
        Versao0065 or Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };

    internal static bool DeclaraExigenciaDeEnvio(string versao) => versao switch
    {
        Versao0059 or Versao0060 or Versao0061 or Versao0062 or Versao0063 or Versao0064 or Versao0065 => false,
        Versao0066 => true,
        _ => throw new ArgumentOutOfRangeException(nameof(versao)),
    };
}
