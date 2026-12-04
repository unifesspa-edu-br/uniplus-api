namespace Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;

internal static class MarcadorDeDestaque
{
    public static bool Aceito(string marcador) => marcador.Equals("INFORMACAO", StringComparison.OrdinalIgnoreCase)
        || marcador.Equals("ERRO", StringComparison.OrdinalIgnoreCase)
        || marcador.Equals("ATENCAO", StringComparison.OrdinalIgnoreCase)
        || marcador.Equals("SUCESSO", StringComparison.OrdinalIgnoreCase);
}
