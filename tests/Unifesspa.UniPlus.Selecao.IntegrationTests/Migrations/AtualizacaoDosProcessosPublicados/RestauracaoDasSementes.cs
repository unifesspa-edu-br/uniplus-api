namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.RetratoDeAtualizacao;

internal static class RestauracaoDasSementes
{
    private const string Conflito = " ON CONFLICT DO NOTHING";

    private const string Consulta = """
        SELECT string_agg(quote_ident(a.attname), ', ' ORDER BY a.attnum) FILTER (WHERE a.attnum = ANY(c.conkey)),
               string_agg(quote_ident(a.attname) || ' = EXCLUDED.' || quote_ident(a.attname), ', ' ORDER BY a.attnum)
                   FILTER (WHERE NOT (a.attnum = ANY(c.conkey)) AND a.attgenerated = '')
        FROM pg_class t JOIN pg_namespace n ON n.oid = t.relnamespace
        JOIN pg_constraint c ON c.conrelid = t.oid AND c.contype = 'p'
        JOIN pg_attribute a ON a.attrelid = t.oid AND a.attnum > 0 AND NOT a.attisdropped
        WHERE n.nspname = @esquema AND t.relname = @tabela
        """;

    internal static async Task<string> PrepararAsync(string sql, string conexao)
    {
        Dictionary<string, string> clausulas = await LerClausulasAsync(conexao);
        return Reescrever(sql, clausulas);
    }

    private static async Task<Dictionary<string, string>> LerClausulasAsync(string conexao)
    {
        await using NpgsqlConnection banco = new(conexao);
        await banco.OpenAsync();
        Dictionary<string, string> clausulas = new(StringComparer.Ordinal);
        foreach (string tabela in TabelasDoRetrato.ComSementeDaMigration)
        {
            clausulas.Add(tabela, await LerClausulaAsync(banco, tabela));
        }
        return clausulas;
    }

    private static async Task<string> LerClausulaAsync(NpgsqlConnection banco, string tabela)
    {
        await using NpgsqlCommand comando = new(Consulta, banco);
        string[] partes = tabela.Split('.');
        comando.Parameters.AddWithValue("esquema", partes[0]);
        comando.Parameters.AddWithValue("tabela", partes[1]);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        if (!await leitor.ReadAsync() || leitor.IsDBNull(0) || leitor.IsDBNull(1))
            throw new InvalidOperationException($"Chave primária ou colunas ausentes em {tabela}.");
        return $" ON CONFLICT ({leitor.GetString(0)}) DO UPDATE SET {leitor.GetString(1)}";
    }

    private static string Reescrever(string sql, Dictionary<string, string> clausulas)
    {
        StringBuilder resultado = new(sql.Length);
        int inicio = 0;
        for (int posicao = 0; posicao < sql.Length; posicao++)
        {
            if (IgnorarTrecho(sql, ref posicao)) continue;
            if (!NoInicioDeLinha(sql, posicao) || !sql.AsSpan(posicao).StartsWith("INSERT INTO ", StringComparison.Ordinal)) continue;
            int fim = FimDaInsercao(sql, posicao);
            string insercao = sql[posicao..fim];
            string tabela = insercao[12..insercao.IndexOf(' ', 12)];
            resultado.Append(sql, inicio, posicao - inicio).Append(Ajustar(insercao, tabela, clausulas));
            inicio = fim;
            posicao = fim - 1;
        }
        return resultado.Append(sql, inicio, sql.Length - inicio).ToString();
    }

    private static string Ajustar(string insercao, string tabela, Dictionary<string, string> clausulas)
    {
        if (!clausulas.TryGetValue(tabela, out string? clausula)) return insercao;
        string sufixo = Conflito + ";";
        if (!insercao.EndsWith(sufixo, StringComparison.Ordinal))
            throw new InvalidOperationException($"Inserção inesperada em {tabela}.");
        return insercao[..^sufixo.Length] + clausula + ";";
    }

    private static int FimDaInsercao(string sql, int inicio)
    {
        for (int posicao = inicio; posicao < sql.Length; posicao++)
        {
            if (IgnorarTrecho(sql, ref posicao)) continue;
            if (sql[posicao] == ';') return posicao + 1;
        }
        throw new InvalidOperationException("Inserção incompleta no retrato.");
    }

    private static bool NoInicioDeLinha(string sql, int posicao) => posicao == 0 || sql[posicao - 1] == '\n';

    private static bool IgnorarTrecho(string sql, ref int posicao)
    {
        if (sql[posicao] is '\'' or '"') { IgnorarAspas(sql, ref posicao); return true; }
        if (sql.AsSpan(posicao).StartsWith("--", StringComparison.Ordinal)) { IgnorarLinha(sql, ref posicao); return true; }
        if (sql[posicao] == '$' && IgnorarCifrao(sql, ref posicao)) return true;
        return false;
    }

    private static void IgnorarAspas(string sql, ref int posicao)
    {
        bool escape = sql[posicao] == '\'' && posicao > 0 && sql[posicao - 1] is 'E' or 'e'
            && (posicao < 2 || !(char.IsAsciiLetterOrDigit(sql[posicao - 2]) || sql[posicao - 2] == '_'));
        char aspas = sql[posicao++];
        while (posicao < sql.Length)
        {
            if (escape && sql[posicao] == '\\') { posicao += 2; continue; }
            if (sql[posicao] != aspas) { posicao++; continue; }
            if (posicao + 1 < sql.Length && sql[posicao + 1] == aspas) { posicao += 2; continue; }
            return;
        }
        throw new InvalidOperationException("Texto entre aspas incompleto no retrato.");
    }

    private static void IgnorarLinha(string sql, ref int posicao)
    {
        int fim = sql.IndexOf('\n', posicao);
        posicao = fim < 0 ? sql.Length - 1 : fim;
    }

    private static bool IgnorarCifrao(string sql, ref int posicao)
    {
        int fim = sql.IndexOf('$', posicao + 1);
        if (fim < 0 || !sql.AsSpan(posicao + 1, fim - posicao - 1).ToString().All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) return false;
        string marcador = sql[posicao..(fim + 1)];
        int fechamento = sql.IndexOf(marcador, fim + 1, StringComparison.Ordinal);
        if (fechamento < 0) throw new InvalidOperationException("Texto entre cifrões incompleto no retrato.");
        posicao = fechamento + marcador.Length - 1;
        return true;
    }
}
