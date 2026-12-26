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
    internal const string Versao0067 = "0.0.67";
    internal const string Versao0068 = "0.0.68";

    /// <summary>As versões que o sistema lê, da mais antiga à atual; a ordem diz a partir de qual cada parte existe.</summary>
    internal static readonly string[] Reconhecidas = [Versao0059, Versao0060, Versao0061, Versao0062, Versao0063, Versao0064, Versao0065, Versao0066, Versao0067, Versao0068];

    internal static bool GuardaAsDeclaracoesDaVersao0060(string versao) => ExisteDesde(Versao0060, versao);

    internal static bool AceitaOrdemDeclaradaDosFormularios(string versao) => ExisteDesde(Versao0061, versao);

    internal static bool DeclaraPublicoDasEtapasEModalidadesDasBancas(string versao) => ExisteDesde(Versao0062, versao);

    internal static bool GuardaOsAssinantesDaFase(string versao) => ExisteDesde(Versao0063, versao);

    internal static bool GuardaACoberturaDoCalendario(string versao) => ExisteDesde(Versao0064, versao);

    internal static bool GuardaOPreenchimentoDasVagas(string versao) => ExisteDesde(Versao0065, versao);

    internal static bool DeclaraExigenciaDeEnvio(string versao) => ExisteDesde(Versao0066, versao);

    internal static bool GuardaAUnidadeDasBancas(string versao) => ExisteDesde(Versao0067, versao);

    internal static bool GuardaAsDeclaracoesDaVersao0068(string versao) => ExisteDesde(Versao0068, versao);

    private static bool ExisteDesde(string primeira, string versao)
    {
        int posicao = Array.IndexOf(Reconhecidas, versao);
        return posicao < 0 ? throw new ArgumentOutOfRangeException(nameof(versao)) : posicao >= Array.IndexOf(Reconhecidas, primeira);
    }
}
