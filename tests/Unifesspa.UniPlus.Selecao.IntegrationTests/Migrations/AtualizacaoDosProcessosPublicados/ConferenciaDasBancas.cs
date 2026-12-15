namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;

internal static class ConferenciaDasBancas
{
    internal static async Task ConferirAsync(BancoParadoNaMigrationAnterior banco)
    {
        (await banco.ContarAsync("SELECT count(*) FROM selecao.bancas_requeridas")).Should().Be(6);
        (await banco.ContarAsync("SELECT count(*) FROM selecao.bancas_da_etapa")).Should().Be(0);
        (await banco.ContarAsync("SELECT count(*) FROM selecao.bancas_requeridas WHERE impede_quem_avaliou_de_julgar_o_recurso IS NULL")).Should().Be(6);
        (await banco.ContarAsync("SELECT count(*) FROM selecao.bancas")).Should().Be(6);
        await using NpgsqlConnection conexao = new(banco.ConnectionString);
        await conexao.OpenAsync();
        (await ConferenciaDeIdentidadesDasBancas.ContarAsync(conexao)).Should().Be(0);
    }

}
