namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class DecisoesDaHomologacaoRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData("UPDATE selecao.decisoes_da_homologacao SET resultado = resultado WHERE id = @id")]
    [InlineData("DELETE FROM selecao.decisoes_da_homologacao WHERE id = @id")]
    [InlineData("TRUNCATE selecao.decisoes_da_homologacao")]
    public async Task Alterar_DecisaoRegistrada_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = await RegistrarAsync(cenario);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        (await FluentActions.Awaiting(() => comando.ExecuteNonQueryAsync()).Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Theory]
    [InlineData("NULL", "item_do_edital", "ciclo_do_item", "resultado", "NULL", "ux_decisoes_da_homologacao_primeira")]
    [InlineData("id", "'outro'", "ciclo_do_item", "resultado", "NULL", "fk_decisoes_da_homologacao_anterior")]
    [InlineData("id", "item_do_edital", "ciclo_do_item + 1", "resultado", "NULL", "fk_decisoes_da_homologacao_anterior")]
    [InlineData("NULL", "'outro'", "ciclo_do_item", "'DEFERIDA'", "decode('01', 'hex')", "ck_decisoes_da_homologacao_texto")]
    [InlineData("NULL", "'outro'", "ciclo_do_item", "'INVALIDA'", "NULL", "ck_decisoes_da_homologacao_resultado")]
    [InlineData("@novo", "'outro'", "ciclo_do_item", "resultado", "NULL", "ck_decisoes_da_homologacao_substitui")]
    public async Task Inserir_DadosQueViolamRestricao_RecusaPeloNome(string anterior, string item, string ciclo, string resultado, string texto, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = await RegistrarAsync(cenario);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        PostgresException erro = await CopiarAsync(conexao, id, anterior, item, ciclo, resultado, texto);
        erro.ConstraintName.Should().Be(restricao);
    }

    [Fact]
    public async Task Inserir_DoisSucessoresDaMesmaDecisao_RecusaSegundo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = await RegistrarAsync(cenario);
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await InserirCopiaAsync(conexao, id, "id", "item_do_edital", "ciclo_do_item", "resultado", "NULL");
        PostgresException erro = await CopiarAsync(conexao, id, "id", "item_do_edital", "ciclo_do_item", "resultado", "NULL");
        erro.ConstraintName.Should().Be("ux_decisoes_da_homologacao_substitui");
    }

    private static async Task<Guid> RegistrarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        MotivoDeDecisaoDoProcesso motivo = CriarMotivo(cenario.ProcessoId);
        cenario.Contexto.AddRange(inscricao, motivo);
        DecisaoDaHomologacaoDaInscricao decisao = DecisaoDaHomologacaoDaInscricao.Registrar(
            OcorrenciaDaHomologacao.Criar(cenario.ProcessoId, "item", 1), inscricao.Id, cenario.VersaoId, cenario.Banca.BancaId,
            new(ResultadoDaDecisaoDaHomologacao.Deferida, motivo.Id, null), new("conta-ficticia", null, CenarioDeDesignacaoParaAutorizacao.Inicio), null).Value!;
        cenario.Contexto.Add(decisao);
        await cenario.Contexto.SaveChangesAsync();
        return decisao.Id;
    }

    private static MotivoDeDecisaoDoProcesso CriarMotivo(Guid processoId)
    {
        ProcessoSeletivo processo = ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("Motivo fictício");
        Guid tipo = processo.CronogramaFases.Single().TipoFaseOrigemId;
        MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
            "MOTIVO_TESTE", "Motivo fictício", null, SentidoDoMotivo.Desfavoravel)).Value!;
        return EscolhaDosMotivos.Incluir(new(processo, LugarDaDecisao.DaFase(tipo), [], origem)).Value!.ParaOProcesso(processoId);
    }

    private static async Task<PostgresException> CopiarAsync(NpgsqlConnection conexao, Guid id, string anterior, string item, string ciclo, string resultado, string texto) =>
        (await FluentActions.Awaiting(() => InserirCopiaAsync(conexao, id, anterior, item, ciclo, resultado, texto)).Should().ThrowAsync<PostgresException>()).Which;

    private static async Task InserirCopiaAsync(NpgsqlConnection conexao, Guid id, string anterior, string item, string ciclo, string resultado, string texto)
    {
        string sql = $"""
            INSERT INTO selecao.decisoes_da_homologacao (id, processo_seletivo_id, versao_configuracao_id, banca_id, inscricao_id,
                item_do_edital, ciclo_do_item, resultado, motivo_id, texto_complementar_cifrado, decidido_por_conta, decidido_em, substitui_id)
            SELECT @novo, processo_seletivo_id, versao_configuracao_id, banca_id, inscricao_id, {item}, {ciclo}, {resultado},
                motivo_id, {texto}, decidido_por_conta, decidido_em, {anterior} FROM selecao.decisoes_da_homologacao WHERE id = @id
            """;
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        comando.Parameters.AddWithValue("novo", Guid.NewGuid());
        (await comando.ExecuteNonQueryAsync()).Should().Be(1);
    }
}
