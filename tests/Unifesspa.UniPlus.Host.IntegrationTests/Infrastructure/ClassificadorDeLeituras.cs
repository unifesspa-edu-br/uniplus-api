namespace Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;

internal static class ClassificadorDeLeituras
{
    public static bool Observa(string sql, string[] tabelas)
    {
        string[] partes = Separar(sql);
        if (!partes.Contains("SELECT", StringComparer.Ordinal))
        {
            return false;
        }

        return tabelas.Any(tabela => ReferenciaTabela(partes, tabela.ToUpperInvariant()));
    }

    public static bool ConsultaDeExistencia(string sql)
    {
        string[] partes = Separar(sql);
        bool exists = partes.Length > 4 && partes[0] == "SELECT" && partes[1] == "EXISTS" && partes[2] == "(";
        int inicio = exists ? 3 : 0;
        if (partes.Length <= inicio + 4 || partes[inicio] != "SELECT" || partes[inicio + 1] != "1"
            || partes[inicio + 2] != "FROM" || partes.Count(p => p == "SELECT") != (exists ? 2 : 1))
        {
            return false;
        }

        return FonteEPredicadoSimples(partes, inicio + 3, exists);
    }

    private static bool FonteEPredicadoSimples(string[] partes, int inicio, bool exists)
    {
        int where = Array.IndexOf(partes, "WHERE", inicio);
        int fim = exists ? partes.Length - 1 : partes.Length - 2;
        if (where < inicio || where >= fim || !FonteSimples(partes[inicio..where])
            || (exists ? partes[fim] != ")" : partes[fim] != "LIMIT" || partes[fim + 1] != "1"))
        {
            return false;
        }

        return PredicadoDoIdentificador(partes[inicio..where], partes[(where + 1)..fim]);
    }

    private static bool PredicadoDoIdentificador(string[] fonte, string[] predicado)
    {
        string alias = fonte.Length == 3 ? fonte[2] : fonte[^1];
        return predicado.Length == 5 && predicado[0] == alias && predicado[1] == "."
            && predicado[2] == "ID" && predicado[3] == "=" && ParametroValido(predicado[4]);
    }

    private static bool ParametroValido(string parametro)
        => parametro.Length > 1 && parametro[0] == '@'
            && parametro[1..].All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private static bool FonteSimples(string[] fonte)
        => fonte.Length is >= 3 and <= 5 && fonte[0] == "AUTORIZACAO" && fonte[1] == "."
            && fonte[2] == "PEDIDOS_DE_CONCESSAO"
            && (fonte.Length != 5 || fonte[3] == "AS");

    private static bool ReferenciaTabela(string[] partes, string tabela)
    {
        for (int i = 0; i + 2 < partes.Length; i++)
        {
            if (partes[i] == "AUTORIZACAO" && partes[i + 1] == "." && partes[i + 2] == tabela
                && (tabela != "ACEITES_DO_TERMO" || ReferenciaPedidoDoAceite(partes, i + 3)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ReferenciaPedidoDoAceite(string[] partes, int aposTabela)
    {
        int indiceAlias = aposTabela < partes.Length && partes[aposTabela] == "AS" ? aposTabela + 1 : aposTabela;
        string alias = indiceAlias < partes.Length ? partes[indiceAlias] : "ACEITES_DO_TERMO";
        for (int i = 0; i < partes.Length; i++)
        {
            if (partes[i] == "PEDIDO_ID" && (i < 2 || partes[i - 1] != "." || partes[i - 2] == alias
                || partes[i - 2] == "ACEITES_DO_TERMO"))
            {
                return true;
            }
        }

        return false;
    }

    private static string[] Separar(string sql)
    {
        string texto = sql.ToUpperInvariant().Replace("\"", "", StringComparison.Ordinal);
        foreach (char sinal in new[] { '(', ')', '.', ',', ';', '=', '<', '>', '+', '-', '*', '/' })
        {
            texto = texto.Replace(sinal.ToString(), $" {sinal} ", StringComparison.Ordinal);
        }

        return texto.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
