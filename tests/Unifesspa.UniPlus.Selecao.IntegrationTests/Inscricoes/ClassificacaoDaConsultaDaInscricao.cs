namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.RegularExpressions;

internal static class ClassificacaoDaConsultaDaInscricao
{
    private const string Identificador = "(?:[a-z_][a-z0-9_]*|\"[a-z_][a-z0-9_]*\")";
    private const string Consulta = @"\A\s*SELECT\s+(?<distinto>DISTINCT\s+)?(?<projecao>.+?)\s+FROM\s+"
        + "(?:selecao|\"selecao\")\\.(?:inscricoes|\"inscricoes\")\\s+(?:AS\\s+)?(?<alias>" + Identificador + @")\s+WHERE\s+(?<filtro>.+?)\s*\z";
    private const string Coluna = @"\A\s*(?<alias>" + Identificador + @")\.(?<nome>id|conta_id|""id""|""conta_id"")"
        + @"(?:\s+AS\s+" + Identificador + @")?\s*\z";
    private static readonly TimeSpan Limite = TimeSpan.FromSeconds(1);
    private const RegexOptions Opcoes = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline;

    public static string TipoDaConsulta(string sql)
    {
        Match consulta = Regex.Match(sql, Consulta, Opcoes, Limite);
        if (!consulta.Success || Regex.IsMatch(consulta.Groups["filtro"].Value, @"\b(?:SELECT|JOIN)\b|;|--|/\*", Opcoes, Limite))
            return "conteudo";
        string[] colunas = consulta.Groups["projecao"].Value.Split(',');
        string alias = consulta.Groups["alias"].Value.Trim('"');
        string[] nomes = colunas.Select(c => NomeDaColuna(c, alias)).ToArray();
        bool distinto = consulta.Groups["distinto"].Success;
        if (!distinto && nomes.Length == 2 && nomes.Contains("id") && nomes.Contains("conta_id")) return "dono";
        return distinto && nomes.Length == 1 && nomes[0] == "conta_id" ? "contas" : "conteudo";
    }

    private static string NomeDaColuna(string coluna, string alias)
    {
        Match resultado = Regex.Match(coluna, Coluna, Opcoes, Limite);
        return resultado.Success && string.Equals(resultado.Groups["alias"].Value.Trim('"'), alias, StringComparison.OrdinalIgnoreCase)
            ? resultado.Groups["nome"].Value.Trim('"').ToLowerInvariant() : string.Empty;
    }
}
