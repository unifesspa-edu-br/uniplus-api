namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Globalization;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal static partial class RetratoRestaurado
{
    private const string Nome = "retrato-main-20261210185401_DesativaOpcaoNaoInformadoDeCorOuRaca.sql";

    internal static Task<string> LerAsync() =>
        RecursosDeMigracao.LerAsync(typeof(RetratoRestaurado).Assembly, Nome);

    internal static async Task RestaurarAsync(BancoParadoNaMigrationAnterior banco, string retrato)
    {
        string sql = await RestauracaoDasSementes.PrepararAsync(retrato, banco.ConnectionString);
        await banco.ExecutarSqlAsync(sql);
    }

    internal static async Task ConferirContagensAsync(BancoParadoNaMigrationAnterior banco, string retrato)
    {
        string cabecalho = retrato[..retrato.IndexOf("-- PostgreSQL database dump", StringComparison.Ordinal)];
        MatchCollection contagens = LinhaDeContagem().Matches(cabecalho);
        contagens.Count.Should().BeGreaterThan(0);
        foreach (Match contagem in contagens)
        {
            string tabela = contagem.Groups[1].Value;
            long esperado = long.Parse(contagem.Groups[2].Value, CultureInfo.InvariantCulture);
            (await banco.ContarAsync($"SELECT count(*) FROM {tabela}")).Should().Be(esperado, $"contagem de {tabela}");
        }
    }

    [GeneratedRegex(@"(?m)^-- ([a-z_]+\.[a-z_]+) \| ([0-9]+)\r?$", RegexOptions.CultureInvariant)]
    private static partial Regex LinhaDeContagem();
}
