namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

public sealed class AtribuicoesDaAvaliacaoRestricoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Instante = CenarioDeDesignacaoParaAutorizacao.Inicio.AddDays(1);
    private static readonly byte[] Justificativa = [1, 2, 3];

    [Fact]
    public async Task Assumir_CadastroSemAvaliador_GravaAAtribuicaoEQuemAvaliaJuntos()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);

        await using UniPlusDbContext leitura = fixture.CreateDbContext();
        (await leitura.AtribuicoesDaAvaliacao.AsNoTracking().SingleAsync(a => a.Id == assumida.Id)).Should().BeEquivalentTo(assumida);
        (await leitura.AvaliacoesDaConvocacao.AsNoTracking().SingleAsync(a => a.Id == assumida.AvaliacaoId))
            .Should().BeEquivalentTo(new { DesignacaoId = cenario.Presidencia.Id, AtribuicaoVigenteId = assumida.Id });
    }

    [Fact]
    public async Task Assumir_DuasPessoasQueLeramOCadastroLivre_RecusaASegunda()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        await using UniPlusDbContext outra = fixture.CreateDbContext();
        AvaliacaoDaConvocacao lidaPorOutra = await outra.AvaliacoesDaConvocacao.SingleAsync(a => a.Id == avaliacao.Id);
        cenario.Contexto.Add(avaliacao.Assumir(cenario.Presidencia, Instante).Value!);
        await cenario.Contexto.SaveChangesAsync();

        outra.Add(lidaPorOutra.Assumir(cenario.VicePresidencia, Instante).Value!);

        (await EncaminhamentosDeTeste.RecusaAoSalvarAsync(outra)).ConstraintName.Should().Be("ux_atribuicoes_da_avaliacao_primeira");
    }

    [Fact]
    public async Task Suceder_MesmaAtribuicaoDuasVezes_RecusaASegunda()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);
        (await SucederAsync(cenario, assumida.AvaliacaoId, assumida.Id, Justificativa)).Should().Be(1);

        await ConferirRecusaAsync(() => SucederAsync(cenario, assumida.AvaliacaoId, assumida.Id, Justificativa), "ux_atribuicoes_da_avaliacao_anterior");
    }

    [Fact]
    public async Task Suceder_AtribuicaoDeOutraAvaliacao_RecusaPeloVinculo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);
        AvaliacaoDaConvocacao outra = await EncaminhamentosDeTeste.GravarUmAsync(cenario);

        await ConferirRecusaAsync(() => SucederAsync(cenario, outra.Id, assumida.Id, Justificativa), "fk_atribuicoes_da_avaliacao_anterior");
    }

    [Fact]
    public async Task Suceder_SemJustificativa_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);

        await ConferirRecusaAsync(() => SucederAsync(cenario, assumida.AvaliacaoId, assumida.Id, null), "ck_atribuicoes_da_avaliacao_justificativa");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(TextoSensivelCifrado.TamanhoMaximoEmBytes + 1)]
    public async Task Suceder_JustificativaForaDoTamanho_Recusa(int tamanho)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);

        await ConferirRecusaAsync(() => SucederAsync(cenario, assumida.AvaliacaoId, assumida.Id, new byte[tamanho]), "ck_atribuicoes_da_avaliacao_cifra");
    }

    [Fact]
    public async Task Suceder_AProprioRegistro_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        Guid id = Guid.CreateVersion7();

        await ConferirRecusaAsync(() => SucederAsync(cenario, avaliacao.Id, id, Justificativa, id), "ck_atribuicoes_da_avaliacao_anterior");
    }

    [Fact]
    public async Task QuemAvalia_SemAtribuicaoVigente_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.avaliacoes_da_convocacao SET designacao_id = {cenario.Presidencia.Id} WHERE id = {avaliacao.Id}"),
            "ck_avaliacoes_da_convocacao_quem_avalia");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AtribuicaoVigente_DeOutraAvaliacaoOuDeOutraDesignacao_RecusaPeloVinculo(bool deOutraAvaliacao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtribuicaoDaAvaliacao assumida = await AssumirAsync(cenario);
        Guid avaliacao = deOutraAvaliacao ? (await EncaminhamentosDeTeste.GravarUmAsync(cenario)).Id : assumida.AvaliacaoId;
        Guid designacao = deOutraAvaliacao ? assumida.DesignacaoId : cenario.VicePresidencia.Id;

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.avaliacoes_da_convocacao SET designacao_id = {designacao}, atribuicao_vigente_id = {assumida.Id} WHERE id = {avaliacao}"),
            "fk_avaliacoes_da_convocacao_atribuicao_vigente");
    }

    [Theory]
    [InlineData("UPDATE selecao.atribuicoes_da_avaliacao SET atribuida_em = atribuida_em WHERE id = {0}")]
    [InlineData("DELETE FROM selecao.atribuicoes_da_avaliacao WHERE id = {0}")]
    [InlineData("TRUNCATE selecao.atribuicoes_da_avaliacao CASCADE")]
    public async Task Alterar_AtribuicaoGravada_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid id = (await AssumirAsync(cenario)).Id;

        (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql, id)).Should().ThrowAsync<PostgresException>())
            .Which.SqlState.Should().Be("23514");
    }

    private static async Task<AtribuicaoDaAvaliacao> AssumirAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        AtribuicaoDaAvaliacao atribuicao = avaliacao.Assumir(cenario.Presidencia, Instante).Value!;
        cenario.Contexto.Add(atribuicao);
        await cenario.Contexto.SaveChangesAsync();
        return atribuicao;
    }

    private static Task<int> SucederAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid avaliacao, Guid anterior, byte[]? justificativa, Guid? id = null) =>
        cenario.Contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.atribuicoes_da_avaliacao
                (id, avaliacao_id, designacao_id, atribuicao_anterior_id, atribuida_por_emissor, atribuida_por_conta_id, atribuida_em, justificativa_cifrada)
            VALUES ({id ?? Guid.CreateVersion7()}, {avaliacao}, {cenario.VicePresidencia.Id}, {anterior}, 'emissor', 'presidente', {Instante}, {justificativa}::bytea)
            """);

    private static async Task ConferirRecusaAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);
}
