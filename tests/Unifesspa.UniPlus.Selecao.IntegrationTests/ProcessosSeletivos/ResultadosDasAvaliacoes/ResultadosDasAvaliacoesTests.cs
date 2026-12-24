namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static PublicacaoDoPreliminarDeTeste;

public sealed class ResultadosDasAvaliacoesTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publicar_ComParecer_GravaOParecerQueVale(bool porBanca)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca parecer = await cadastro.ConcluirEGravarAsync();
        PublicacaoDoPreliminarDeTeste publicacao = await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso ato = publicacao.Preliminar(banca: porBanca ? publicacao.Encaminhamento.BancaId : null);

        await GravarAsync(cenario, ato, DoParecerQueVale(ato, cadastro));

        ResultadoDaAvaliacao lido = (await LerAsync(cadastro.Avaliacao.Id)).Should().ContainSingle().Subject;
        (lido.AtoId, lido.Origem, lido.ParecerId).Should().Be((ato.Id, OrigemDoResultadoDaAvaliacao.Parecer, parecer.Id));
    }

    [Fact]
    public async Task Publicar_NovoCicloComOMesmoParecer_GravaOutroResultado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca parecer = await cadastro.ConcluirEGravarAsync();
        PublicacaoDoPreliminarDeTeste publicacao = await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso primeiro = publicacao.Preliminar();
        AtoDoProcesso segundo = publicacao.SegundoCiclo(primeiro);

        await GravarAsync(cenario, primeiro, DoParecerQueVale(primeiro, cadastro));
        await GravarAsync(cenario, segundo, DoParecerQueVale(segundo, cadastro));

        (await LerAsync(cadastro.Avaliacao.Id)).Select(static r => (r.AtoId, r.ParecerId)).Should()
            .BeEquivalentTo([(primeiro.Id, parecer.Id), (segundo.Id, parecer.Id)]);
    }

    [Theory]
    [InlineData("outraChamada")]
    [InlineData("outraBanca")]
    [InlineData("semChamada")]
    [InlineData("definitivo")]
    [InlineData("errata")]
    public async Task Publicar_AtoQueNaoEOPreliminarDaAvaliacao_Recusa(string caso)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await ComParecerAsync(cenario);
        PublicacaoDoPreliminarDeTeste publicacao = await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso preliminar = publicacao.Preliminar();
        await GravarAsync(cenario, preliminar);
        Guid outraBanca = (await cenario.BancaDaEtapaAsync()).BancaId;
        AtoDoProcesso ato = AtoQueNaoEOPreliminarDaAvaliacao(caso, publicacao, preliminar, outraBanca);

        await ConferirRecusaAsync(cenario, "ck_resultados_das_avaliacoes_publicacao", ato, DoParecerQueVale(ato, cadastro));
    }

    [Fact]
    public async Task Publicar_AMesmaAvaliacaoDuasVezes_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await ComParecerAsync(cenario);
        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();

        await ConferirRecusaAsync(cenario, "ux_resultados_das_avaliacoes_ato_avaliacao", ato,
            DoParecerQueVale(ato, cadastro), DoParecerQueVale(ato, cadastro));
    }

    [Theory]
    [InlineData("OUTRA", "ck_resultados_das_avaliacoes_origem")]
    [InlineData("PARECER", "fk_resultados_das_avaliacoes_parecer")]
    public async Task Incluir_OrigemDesconhecidaOuParecerDeOutraAvaliacao_Recusa(string origem, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        ParecerDaBanca deOutra = await (await CadastroComParecerDeTeste.IncluirAsync(cenario)).ConcluirEGravarAsync();
        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, avaliacao)).Preliminar();
        await GravarAsync(cenario, ato);

        await ConferirViolacaoAsync(() => InserirAsync(cenario, ato, avaliacao, origem, deOutra.Id), restricao);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Incluir_ParecerQueNaoValeMais_Recusa(bool substituido)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca anterior = await cadastro.ConcluirEGravarAsync();
        await cadastro.DevolverEGravarAsync();
        if (substituido)
        {
            await cadastro.ConcluirEGravarAsync(anterior);
        }

        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();
        await GravarAsync(cenario, ato);

        await ConferirViolacaoAsync(() => InserirAsync(cenario, ato, cadastro.Avaliacao, "PARECER", anterior.Id),
            "ck_resultados_das_avaliacoes_parecer_vigente");
    }

    [Theory]
    [InlineData("UPDATE selecao.resultados_das_avaliacoes SET id = id")]
    [InlineData("DELETE FROM selecao.resultados_das_avaliacoes")]
    [InlineData("TRUNCATE selecao.resultados_das_avaliacoes")]
    public async Task Alterar_ResultadoPublicado_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await ComParecerAsync(cenario);
        AtoDoProcesso ato = (await PublicacaoDoPreliminarDeTeste.DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();
        await GravarAsync(cenario, ato, DoParecerQueVale(ato, cadastro));

        PostgresException recusa = (await FluentActions.Awaiting(() => cenario.Contexto.Database.ExecuteSqlRawAsync(sql))
            .Should().ThrowAsync<PostgresException>()).Which;

        (recusa.SqlState, recusa.TableName).Should().Be(("23514", "resultados_das_avaliacoes"));
    }

    [Fact]
    public async Task TrocarOEncaminhamentoDaAvaliacao_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        Guid outro = (await EncaminhamentosDeTeste.GravarUmAsync(cenario)).EncaminhamentoId;

        await ConferirViolacaoAsync(() => cenario.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.avaliacoes_da_convocacao SET encaminhamento_id = {outro} WHERE id = {avaliacao.Id}"),
            "ck_avaliacoes_da_convocacao_encaminhamento");
    }

    private static async Task<CadastroComParecerDeTeste> ComParecerAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await cadastro.ConcluirEGravarAsync();
        return cadastro;
    }

    private static ResultadoDaAvaliacao DoParecerQueVale(AtoDoProcesso ato, CadastroComParecerDeTeste cadastro) =>
        ResultadoDaAvaliacao.DoParecerVigente(ato.Id, cadastro.Avaliacao.Id, cadastro.Avaliacao.ParecerVigenteId!.Value);

    private static AtoDoProcesso AtoQueNaoEOPreliminarDaAvaliacao(
        string caso, PublicacaoDoPreliminarDeTeste publicacao, AtoDoProcesso preliminar, Guid outraBanca) =>
        caso switch
        {
            "outraChamada" => publicacao.Preliminar(chamada: Guid.CreateVersion7()),
            "outraBanca" => publicacao.Preliminar(banca: outraBanca),
            "semChamada" => publicacao.SemChamada(),
            "definitivo" => publicacao.Definitivo(preliminar),
            _ => publicacao.Errata(preliminar),
        };

    private static Task<int> InserirAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, AtoDoProcesso ato, AvaliacaoDaConvocacao avaliacao, string origem, Guid parecer) =>
        cenario.Contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO selecao.resultados_das_avaliacoes (id, ato_id, avaliacao_id, origem, parecer_id) VALUES ({Guid.CreateVersion7()}, {ato.Id}, {avaliacao.Id}, {origem}, {parecer})");

    // A conferência adiada recusa ao confirmar a transação, fora do comando, e chega sem o invólucro do EF.
    private static async Task ConferirRecusaAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, string restricao, AtoDoProcesso ato, params ResultadoDaAvaliacao[] resultados)
    {
        Exception recusa = (await FluentActions.Awaiting(() => GravarAsync(cenario, ato, resultados)).Should().ThrowAsync<Exception>()).Which;

        (recusa as PostgresException ?? recusa.InnerException).Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(restricao);
    }

    private static async Task ConferirViolacaoAsync(Func<Task<int>> operacao, string restricao) =>
        (await operacao.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be(restricao);

    private async Task<List<ResultadoDaAvaliacao>> LerAsync(Guid avaliacaoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.ResultadosDasAvaliacoes.AsNoTracking().Where(r => r.AvaliacaoId == avaliacaoId).ToListAsync();
    }
}
