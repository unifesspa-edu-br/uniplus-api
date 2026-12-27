namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.IntegrationTests.PublicacoesComContexto;

/// <summary>
/// Faz o banco recusar um número definido de gravações do encaminhamento de uma só convocação até ser desarmada.
/// A contagem fica numa sequência que conserva o número mesmo quando a transação é desfeita.
/// </summary>
internal sealed class FalhaForcadaAoEncaminhar : IAsyncDisposable
{
    private const string Remocao = """
        DROP TRIGGER IF EXISTS falha_do_encaminhamento_de_teste ON selecao.encaminhamentos_da_convocacao;
        DROP FUNCTION IF EXISTS selecao.falha_do_encaminhamento_de_teste();
        DROP SEQUENCE IF EXISTS selecao.gravacoes_do_encaminhamento_de_teste;
        """;

    private readonly ConvocadosParaAsBancasDeTeste _bancas;

    private FalhaForcadaAoEncaminhar(ConvocadosParaAsBancasDeTeste bancas) => _bancas = bancas;

    internal static async Task<FalhaForcadaAoEncaminhar> ArmarAsync(ConvocadosParaAsBancasDeTeste bancas, Guid convocacaoId, int falhas)
    {
        await ExecutarAsync(bancas, $"""
            CREATE SEQUENCE selecao.gravacoes_do_encaminhamento_de_teste;
            CREATE FUNCTION selecao.falha_do_encaminhamento_de_teste() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF nextval('selecao.gravacoes_do_encaminhamento_de_teste') <= {falhas} THEN
                    RAISE EXCEPTION 'falha forçada ao gravar o encaminhamento';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER falha_do_encaminhamento_de_teste BEFORE INSERT ON selecao.encaminhamentos_da_convocacao
                FOR EACH ROW WHEN (NEW.convocacao_id = '{convocacaoId}') EXECUTE FUNCTION selecao.falha_do_encaminhamento_de_teste();
            """);
        return new(bancas);
    }

    /// <summary>Quantas vezes o host tentou gravar o encaminhamento, com ou sem falha.</summary>
    internal Task<int> TentativasAsync() => _bancas.NoBancoAsync(static db => db.Database
        .SqlQuery<int>($"SELECT coalesce(pg_sequence_last_value('selecao.gravacoes_do_encaminhamento_de_teste'::regclass), 0)::int AS \"Value\"")
        .SingleAsync());

    internal async Task DesarmarAsync() => await ExecutarAsync(_bancas, Remocao);

    public async ValueTask DisposeAsync() => await DesarmarAsync();

    private static Task<bool> ExecutarAsync(ConvocadosParaAsBancasDeTeste bancas, string comando) => bancas.NoBancoAsync(async db =>
    {
        await db.Database.OpenConnectionAsync();
        await CenarioDasPublicacoesComContexto.ExecutarAsync((NpgsqlConnection)db.Database.GetDbConnection(), comando);
        return true;
    });
}
