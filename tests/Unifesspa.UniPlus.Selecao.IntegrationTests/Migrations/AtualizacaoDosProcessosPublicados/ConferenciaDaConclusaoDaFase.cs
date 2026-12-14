namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Migrations.AtualizacaoDosProcessosPublicados;

using System.Text.Json;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Monolito.TestSupport.Migracoes;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

internal static class ConferenciaDaConclusaoDaFase
{
    internal static async Task ConferirEstruturaEVazioAsync(BancoParadoNaMigrationAnterior banco)
    {
        (await banco.ContarAsync("SELECT count(*) FROM selecao.conclusoes_de_fase")).Should().Be(0);
        string[] restricoes = await LerRestricoesAsync(banco);
        restricoes.Should().Contain("PRIMARY KEY (inscricao_id, fase_chave)");
        restricoes.Should().Contain("FOREIGN KEY (inscricao_id) REFERENCES selecao.inscricoes(id)");
        restricoes.Should().Contain("FOREIGN KEY (versao_configuracao_id) REFERENCES selecao.versoes_configuracao(id)");
        restricoes.Should().ContainSingle(restricao => restricao.StartsWith("CHECK ", StringComparison.Ordinal)
            && restricao.Contains("origem", StringComparison.Ordinal) && restricao.Contains("'ENVIO'", StringComparison.Ordinal)
            && restricao.Contains("'RETIFICACAO'", StringComparison.Ordinal));
    }

    private static Task<string[]> LerRestricoesAsync(BancoParadoNaMigrationAnterior banco) =>
        banco.LerStringsAsync("""
            SELECT pg_get_constraintdef(restricao.oid)
            FROM pg_catalog.pg_constraint restricao
            JOIN pg_catalog.pg_class tabela ON tabela.oid = restricao.conrelid
            JOIN pg_catalog.pg_namespace esquema ON esquema.oid = tabela.relnamespace
            WHERE esquema.nspname = 'selecao' AND tabela.relname = 'conclusoes_de_fase'
            ORDER BY 1
            """);

    internal static void ConferirFormularioEnviado(JsonElement anterior, JsonElement corpo)
    {
        InscricaoDto inscricao = corpo.Deserialize<InscricaoDto>(JsonSerializerOptions.Web)!;
        inscricao.Should().NotBeNull();
        inscricao.FormulariosEnviados.Should().ContainSingle();
        EnvioDeFormulario envio = inscricao.FormulariosEnviados.Single();
        JsonElement preenchimento = anterior.GetProperty("preenchimento");
        envio.FormularioCodigo.Should().Be(preenchimento.GetProperty("formulario_codigo").GetString());
        envio.FaseChave.Should().Be(preenchimento.GetProperty("fase_chave").GetString());
        envio.VersaoConfiguracaoId.Should().Be(preenchimento.GetProperty("versao_configuracao_id").GetGuid());
        envio.EnviadoEm.Should().Be(preenchimento.GetProperty("enviado_em").GetDateTimeOffset());
    }

    internal static async Task ConferirEnvioAsync(BancoParadoNaMigrationAnterior banco, Guid inscricao)
    {
        await using NpgsqlConnection conexao = new(banco.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new("""
            SELECT count(*) FROM selecao.conclusoes_de_fase conclusao
            JOIN selecao.preenchimentos_do_formulario preenchimento
              ON preenchimento.inscricao_id = conclusao.inscricao_id AND preenchimento.fase_chave = conclusao.fase_chave
            WHERE conclusao.inscricao_id = @inscricao AND conclusao.origem = 'ENVIO'
              AND preenchimento.formulario_codigo = 'INSCRICAO' AND preenchimento.situacao = 'ENVIADO'
            """, conexao);
        comando.Parameters.AddWithValue("inscricao", inscricao);
        ((long)(await comando.ExecuteScalarAsync())!).Should().Be(1);
    }
}
