namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EstadoDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_InscricaoEnviada_NaoAlteraDadosDaApuracao()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        await GravarCalculadoAsync(cenario, ids[0]);
        await GravarRetornoAsync(cenario, ids);
        string[] antes = await FotografarAsync(cenario);
        (await cenario.ConsultarAsync()).Itens.Should().ContainSingle();
        string[] depois = await FotografarAsync(cenario);
        depois.Should().Equal(antes);
    }

    private static async Task GravarRetornoAsync(CenarioDaConsultaComPostgres cenario, Guid[] ids)
    {
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(ids);
        ResultadoDoCruzamento retorno = new([new InscritoComNota(ids[0], "240000000001", LotesDoEnemDeTeste.Areas())], [], []);
        await apoio.ReceberAsync(envio, retorno);
    }

    private static async Task GravarCalculadoAsync(CenarioDaConsultaComPostgres cenario, Guid id)
    {
        cenario.Banco.RespostasDaInscricao.Add(new RespostaDaInscricaoRecord
        {
            Id = Guid.CreateVersion7(),
            InscricaoId = id,
            PreenchimentoId = id,
            DadoCodigo = "IDADE",
            Origem = OrigemDaResposta.Calculada,
            Tipo = TipoDoValorDeResposta.Numero,
            ValorNumero = 20,
            DataDeReferencia = new DateOnly(2026, 1, 1)
        });
        await cenario.Banco.SaveChangesAsync();
        cenario.Banco.ChangeTracker.Clear();
    }

    private static async Task<string[]> FotografarAsync(CenarioDaConsultaComPostgres cenario)
    {
        await using NpgsqlConnection conexao = new(cenario.Banco.Database.GetConnectionString());
        await conexao.OpenAsync();
        List<string> linhas = [];
        foreach (string consulta in Consultas()) linhas.AddRange(await LerAsync(conexao, consulta, cenario.Processo.ProcessoId));
        return [.. linhas.Order(StringComparer.Ordinal)];
    }

    private static async Task<IReadOnlyList<string>> LerAsync(NpgsqlConnection conexao, string consulta, Guid processo)
    {
        await using NpgsqlCommand comando = new(consulta, conexao);
        comando.Parameters.AddWithValue("processo", processo);
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        List<string> linhas = [];
        while (await leitor.ReadAsync()) linhas.Add(leitor.GetString(0));
        return linhas;
    }

    private static string[] Consultas() =>
    [
        "SELECT 'inscricao:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.inscricoes t WHERE t.processo_seletivo_id = @processo",
        "SELECT 'preenchimento:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.preenchimentos_do_formulario t JOIN selecao.inscricoes i ON i.id = t.inscricao_id WHERE i.processo_seletivo_id = @processo",
        "SELECT 'resposta:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.respostas_da_inscricao t JOIN selecao.inscricoes i ON i.id = t.inscricao_id WHERE i.processo_seletivo_id = @processo",
        "SELECT 'envio:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.geracoes_de_envio_ao_inep t WHERE t.processo_seletivo_id = @processo",
        "SELECT 'importacao:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.importacoes_de_notas_do_enem t WHERE t.processo_seletivo_id = @processo",
        "SELECT 'recebimento:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.recebimentos_de_parte_do_envio t JOIN selecao.geracoes_de_envio_ao_inep e ON e.id = t.geracao_de_envio_id WHERE e.processo_seletivo_id = @processo",
        "SELECT 'parte:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.inscricoes_na_parte_do_envio t JOIN selecao.geracoes_de_envio_ao_inep e ON e.id = t.geracao_de_envio_id WHERE e.processo_seletivo_id = @processo",
        "SELECT 'inscrito:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.inscritos_da_importacao t JOIN selecao.importacoes_de_notas_do_enem l ON l.id = t.importacao_id WHERE l.processo_seletivo_id = @processo",
        "SELECT 'ocorrencia:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.ocorrencias_da_importacao t JOIN selecao.importacoes_de_notas_do_enem l ON l.id = t.importacao_id WHERE l.processo_seletivo_id = @processo",
        "SELECT 'lancamento:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.lancamentos_de_nota t JOIN selecao.origens_importacao_nota o ON o.lancamento_id = t.id JOIN selecao.importacoes_de_notas_do_enem l ON l.id = o.importacao_id WHERE l.processo_seletivo_id = @processo",
        "SELECT 'origem_da_nota:' || o.xmin::text || ':' || to_jsonb(o)::text FROM selecao.origens_importacao_nota o JOIN selecao.importacoes_de_notas_do_enem l ON l.id = o.importacao_id WHERE l.processo_seletivo_id = @processo",
        "SELECT 'avaliacao:' || t.xmin::text || ':' || to_jsonb(t)::text FROM selecao.avaliacoes_da_etapa t JOIN selecao.importacoes_de_notas_do_enem l ON l.id = t.importacao_id WHERE l.processo_seletivo_id = @processo"
    ];
}
