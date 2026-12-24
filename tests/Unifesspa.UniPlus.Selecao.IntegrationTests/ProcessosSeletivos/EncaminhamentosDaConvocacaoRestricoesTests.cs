namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class EncaminhamentosDaConvocacaoRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string AlteraAAvaliacao = "UPDATE selecao.avaliacoes_da_convocacao SET encaminhamento_id = encaminhamento_id WHERE encaminhamento_id = @id";

    // O domínio não constrói o número zero: a linha entra por SQL, como cópia de um encaminhamento gravado.
    private const string CopiaComNumeroDaChamadaZero = """
        INSERT INTO selecao.encaminhamentos_da_convocacao
        SELECT copia.* FROM selecao.encaminhamentos_da_convocacao AS gravado,
            jsonb_populate_record(gravado, jsonb_build_object(
                'id', gen_random_uuid(), 'convocacao_id', gen_random_uuid(), 'numero_da_chamada', 0)) AS copia
        WHERE gravado.id = @id
        """;

    // A análise é identificada pela primeira banca dela. A banca da fase não tem etapa; as duas de etapa são análises diferentes da mesma etapa.
    [Fact]
    public async Task Incluir_DuasAnalisesDaMesmaEtapaEADaFase_AceitaUmaBancaEmCada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario =
            await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture.CreateDbContext, comSegundaBancaDeEtapa: true);
        Guid[] bancas = await BancasDeTresAnalisesAsync(cenario);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);

        foreach (Guid banca in bancas)
            EncaminhamentosDeTeste.Incluir(cenario, convocacao, banca);
        await cenario.Contexto.SaveChangesAsync();

        (await BancasGravadasAsync(convocacao.Id)).Should().BeEquivalentTo(bancas);
    }

    private static async Task<Guid[]> BancasDeTresAnalisesAsync(CenarioDeDesignacaoParaAutorizacao cenario) =>
    [
        cenario.Banca.BancaId,
        (await cenario.BancaDaEtapaAsync()).BancaId,
        (await cenario.BancaDaEtapaAsync(TipoDeBanca.Heteroidentificacao)).BancaId,
    ];

    [Fact]
    public async Task Incluir_SegundaBancaNaMesmaAnalise_RecusaPeloIndiceUnico()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid outraBanca = (await cenario.BancaDaEtapaAsync()).BancaId;
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);

        // A análise é a da fase, sem etapa.
        EncaminhamentosDeTeste.Incluir(cenario, convocacao, cenario.Banca.BancaId);
        EncaminhamentosDeTeste.Incluir(cenario, convocacao, outraBanca, primeiraDaAnalise: cenario.Banca.BancaId);

        (await EncaminhamentosDeTeste.RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be("ux_encaminhamentos_da_convocacao_convocacao_analise");
    }

    [Fact]
    public async Task Incluir_DuasConvocacoesDaMesmaInscricao_AceitaAsDuas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada primeira = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        ConvocacaoDaChamada segunda = primeira with { Id = Guid.CreateVersion7() };

        EncaminhamentosDeTeste.Incluir(cenario, primeira, cenario.Banca.BancaId);
        EncaminhamentosDeTeste.Incluir(cenario, segunda, cenario.Banca.BancaId);

        await FluentActions.Awaiting(() => cenario.Contexto.SaveChangesAsync()).Should().NotThrowAsync();
    }

    [Theory]
    [InlineData("banca", "fk_encaminhamentos_da_convocacao_banca")]
    [InlineData("primeira", "fk_encaminhamentos_da_convocacao_primeira_banca")]
    [InlineData("versao", "fk_encaminhamentos_da_convocacao_versao")]
    public async Task Incluir_BancaOuVersaoDeOutroProcesso_RecusaPeloVinculo(string deOutro, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);

        EncaminhamentosDeTeste.Incluir(cenario, convocacao, deOutro == "banca" ? outro.Banca.BancaId : cenario.Banca.BancaId,
            primeiraDaAnalise: deOutro == "primeira" ? outro.Banca.BancaId : cenario.Banca.BancaId,
            versao: deOutro == "versao" ? outro.VersaoId : cenario.VersaoId);

        (await EncaminhamentosDeTeste.RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be(restricao);
    }

    [Fact]
    public async Task Incluir_Encaminhamento_LeONumeroDaChamadaGravado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await EncaminhamentosDeTeste.GravarUmAsync(cenario)).EncaminhamentoId;

        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        EncaminhamentoDaConvocacao gravado = await leitura.EncaminhamentosDaConvocacao.SingleAsync(e => e.Id == id);

        gravado.NumeroDaChamada.Should().Be(EncaminhamentosDeTeste.NumeroDaChamadaDeTeste);
    }

    [Fact]
    public async Task Incluir_NumeroDaChamadaZero_RecusaPeloBanco()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await EncaminhamentosDeTeste.GravarUmAsync(cenario)).EncaminhamentoId;

        PostgresException recusa = (await FluentActions.Awaiting(() => ExecutarAsync(CopiaComNumeroDaChamadaZero, id))
            .Should().ThrowAsync<PostgresException>()).Which;

        recusa.ConstraintName.Should().Be("ck_encaminhamentos_da_convocacao_numero_da_chamada");
    }

    [Theory]
    [InlineData("UPDATE selecao.encaminhamentos_da_convocacao SET numero_da_chamada = numero_da_chamada WHERE id = @id")]
    [InlineData("DELETE FROM selecao.encaminhamentos_da_convocacao WHERE id = @id")]
    [InlineData("TRUNCATE selecao.encaminhamentos_da_convocacao CASCADE")]
    public async Task Alterar_EncaminhamentoGravado_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await EncaminhamentosDeTeste.GravarUmAsync(cenario)).EncaminhamentoId;

        (await FluentActions.Awaiting(() => ExecutarAsync(sql, id)).Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Incluir_SegundaAvaliacaoDoEncaminhamento_RecusaPeloIndiceUnico()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        EncaminhamentoDaConvocacao encaminhamento = await cenario.Contexto.EncaminhamentosDaConvocacao.SingleAsync(e => e.Id == avaliacao.EncaminhamentoId);
        cenario.Contexto.ChangeTracker.Clear();

        cenario.Contexto.Add(AvaliacaoDaConvocacao.Do(encaminhamento));

        (await EncaminhamentosDeTeste.RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be("ux_avaliacoes_da_convocacao_encaminhamento");
    }

    [Fact]
    public async Task Alterar_AvaliacaoMudadaPorOutraTransacao_RecusaPorConcorrencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        (await ExecutarAsync(AlteraAAvaliacao, avaliacao.EncaminhamentoId)).Should().Be(1);

        cenario.Contexto.Remove(avaliacao);

        await FluentActions.Awaiting(() => cenario.Contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    private async Task<Guid[]> BancasGravadasAsync(Guid convocacaoId)
    {
        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        return await leitura.EncaminhamentosDaConvocacao.Where(e => e.ConvocacaoId == convocacaoId).Select(e => e.BancaId).ToArrayAsync();
    }

    private async Task<int> ExecutarAsync(string sql, Guid id)
    {
        await using NpgsqlConnection conexao = new(fixture.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(sql, conexao);
        comando.Parameters.AddWithValue("id", id);
        return await comando.ExecuteNonQueryAsync();
    }
}
