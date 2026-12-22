namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

public sealed class EncaminhamentosDaConvocacaoRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const string AlteraAAvaliacao = "UPDATE selecao.avaliacoes_da_convocacao SET encaminhamento_id = encaminhamento_id WHERE encaminhamento_id = @id";

    [Fact]
    public async Task Incluir_DuasBancas_GravaSoQuandoATransacaoEConfirmada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid outraBanca = (await cenario.BancaDaEtapaAsync()).BancaId;
        ConvocacaoDaChamada convocacao = await ConvocarAsync(cenario);

        await IncluirAsync(cenario, cenario.VersaoId, convocacao, cenario.Banca.BancaId, outraBanca);

        (await BancasGravadasAsync(convocacao.Id)).Should().BeEmpty();
        await cenario.Contexto.SaveChangesAsync();
        (await BancasGravadasAsync(convocacao.Id)).Should().BeEquivalentTo([cenario.Banca.BancaId, outraBanca]);
    }

    [Fact]
    public async Task Incluir_MesmaBancaDuasVezes_RecusaPeloIndiceUnico()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await ConvocarAsync(cenario);

        await IncluirAsync(cenario, cenario.VersaoId, convocacao, cenario.Banca.BancaId, cenario.Banca.BancaId);

        (await RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be("ux_encaminhamentos_da_convocacao_convocacao_banca");
    }

    [Theory]
    [InlineData(true, "fk_encaminhamentos_da_convocacao_banca")]
    [InlineData(false, "fk_encaminhamentos_da_convocacao_versao")]
    public async Task Incluir_BancaOuVersaoDeOutroProcesso_RecusaPeloVinculo(bool bancaDeOutro, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outro = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await ConvocarAsync(cenario);

        await IncluirAsync(cenario, bancaDeOutro ? cenario.VersaoId : outro.VersaoId, convocacao,
            bancaDeOutro ? outro.Banca.BancaId : cenario.Banca.BancaId);

        (await RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be(restricao);
    }

    [Theory]
    [InlineData("UPDATE selecao.encaminhamentos_da_convocacao SET posicao = posicao WHERE id = @id")]
    [InlineData("DELETE FROM selecao.encaminhamentos_da_convocacao WHERE id = @id")]
    [InlineData("TRUNCATE selecao.encaminhamentos_da_convocacao CASCADE")]
    public async Task Alterar_EncaminhamentoGravado_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await GravarUmAsync(cenario)).EncaminhamentoId;

        (await FluentActions.Awaiting(() => ExecutarAsync(sql, id)).Should().ThrowAsync<PostgresException>()).Which.SqlState.Should().Be("23514");
    }

    [Fact]
    public async Task Incluir_SegundaAvaliacaoDoEncaminhamento_RecusaPeloIndiceUnico()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await GravarUmAsync(cenario);
        EncaminhamentoDaConvocacao encaminhamento = await cenario.Contexto.EncaminhamentosDaConvocacao.SingleAsync(e => e.Id == avaliacao.EncaminhamentoId);
        cenario.Contexto.ChangeTracker.Clear();

        cenario.Contexto.Add(AvaliacaoDaConvocacao.Do(encaminhamento));

        (await RecusaAoSalvarAsync(cenario.Contexto)).ConstraintName.Should().Be("ux_avaliacoes_da_convocacao_encaminhamento");
    }

    [Fact]
    public async Task Alterar_AvaliacaoMudadaPorOutraTransacao_RecusaPorConcorrencia()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await GravarUmAsync(cenario);
        (await ExecutarAsync(AlteraAAvaliacao, avaliacao.EncaminhamentoId)).Should().Be(1);

        cenario.Contexto.Remove(avaliacao);

        await FluentActions.Awaiting(() => cenario.Contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    private static async Task<ConvocacaoDaChamada> ConvocarAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        InscricaoRecord inscricao = ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(cenario.ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio);
        cenario.Contexto.Add(inscricao);
        await cenario.Contexto.SaveChangesAsync();
        return new(Guid.CreateVersion7(), inscricao.Id, 1, "AC");
    }

    private static Task IncluirAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid versao, ConvocacaoDaChamada convocacao, params Guid[] bancas) =>
        new GravacaoDosEncaminhamentos(new EncaminhamentosDaConvocacaoRepository(cenario.Contexto), TimeProvider.System).IncluirAsync(
            new(Guid.CreateVersion7(), cenario.ProcessoId, versao), [new(convocacao, bancas)], CancellationToken.None);

    private static async Task<AvaliacaoDaConvocacao> GravarUmAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        await IncluirAsync(cenario, cenario.VersaoId, await ConvocarAsync(cenario), cenario.Banca.BancaId);
        await cenario.Contexto.SaveChangesAsync();
        return cenario.Contexto.AvaliacoesDaConvocacao.Local.Single();
    }

    private static async Task<PostgresException> RecusaAoSalvarAsync(UniPlusDbContext contexto) =>
        (await FluentActions.Awaiting(() => contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>().Subject;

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
