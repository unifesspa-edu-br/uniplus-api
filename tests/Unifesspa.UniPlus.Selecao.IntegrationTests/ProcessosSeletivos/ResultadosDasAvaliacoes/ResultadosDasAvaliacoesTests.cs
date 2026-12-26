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
using static RecusaDoResultadoDeTeste;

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
        PublicacaoDoPreliminarDeTeste publicacao = await DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso ato = publicacao.Preliminar(banca: porBanca ? cenario.Banca.BancaId : null);

        await GravarAsync(cenario, ato, DoParecerQueVale(ato, cadastro));

        ResultadoDaAvaliacao lido = (await LerAsync(cadastro.Avaliacao.Id)).Should().ContainSingle().Subject;
        (lido.AtoId, lido.Origem, lido.ParecerId).Should().Be((ato.Id, OrigemDoResultadoDaAvaliacao.Parecer, (Guid?)parecer.Id));
    }

    [Fact]
    public async Task Publicar_NovoCicloComOMesmoParecer_GravaOutroResultado()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        ParecerDaBanca parecer = await cadastro.ConcluirEGravarAsync();
        PublicacaoDoPreliminarDeTeste publicacao = await DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso primeiro = publicacao.Preliminar();
        AtoDoProcesso segundo = publicacao.SegundoCiclo(primeiro);

        await GravarAsync(cenario, primeiro, DoParecerQueVale(primeiro, cadastro));
        await GravarAsync(cenario, segundo, DoParecerQueVale(segundo, cadastro));

        (await LerAsync(cadastro.Avaliacao.Id)).Select(static r => (r.AtoId, r.ParecerId)).Should()
            .BeEquivalentTo([(primeiro.Id, (Guid?)parecer.Id), (segundo.Id, (Guid?)parecer.Id)]);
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
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await cadastro.ConcluirEGravarAsync();
        PublicacaoDoPreliminarDeTeste publicacao = await DaAvaliacaoAsync(cenario, cadastro.Avaliacao);
        AtoDoProcesso preliminar = publicacao.Preliminar();
        await GravarAsync(cenario, preliminar);
        Guid outraBanca = (await cenario.BancaDaEtapaAsync()).BancaId;
        AtoDoProcesso ato = AtoQueNaoEOPreliminarDaAvaliacao(caso, publicacao, preliminar, outraBanca);

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, DoParecerQueVale(ato, cadastro)),
            "ck_resultados_das_avaliacoes_publicacao");
    }

    [Fact]
    public async Task Publicar_AMesmaAvaliacaoDuasVezes_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await cadastro.ConcluirEGravarAsync();
        AtoDoProcesso ato = (await DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();
        ResultadoDaAvaliacao[] repetidos =
            [DoParecerQueVale(ato, cadastro), DoParecerQueVale(ato, cadastro)];

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, repetidos), "ux_resultados_das_avaliacoes_ato_avaliacao");
    }

    [Theory]
    [InlineData("SEM_ENVIO", "avaliacao", "ck_resultados_das_avaliacoes_avaliacao")]
    [InlineData("PARECER", "parecer convocacao inscricao", "ck_resultados_das_avaliacoes_avaliacao")]
    [InlineData("PARECER", "avaliacao parecer convocacao inscricao", "ck_resultados_das_avaliacoes_convocacao")]
    [InlineData("PARECER", "avaliacao parecer inscricao", "ck_resultados_das_avaliacoes_convocacao")]
    [InlineData("SEM_ENVIO", "inscricao", "ck_resultados_das_avaliacoes_convocacao")]
    [InlineData("SEM_ENVIO", "convocacao", "ck_resultados_das_avaliacoes_convocacao")]
    [InlineData("SEM_ENVIO", "parecer convocacao inscricao", "ck_resultados_das_avaliacoes_parecer")]
    [InlineData("PARECER", "avaliacao", "ck_resultados_das_avaliacoes_parecer")]
    [InlineData("OUTRA", "avaliacao", "ck_resultados_das_avaliacoes_origem")]
    public async Task Incluir_ColunasIncoerentesComAOrigem_Recusa(string origem, string preenchidas, string restricao)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();
        await GravarAsync(cenario, ato);
        ArgumentNullException.ThrowIfNull(preenchidas);
        string[] colunas = preenchidas.Split(' ');
        Guid? Valor(string coluna) => colunas.Contains(coluna, StringComparer.Ordinal) ? Guid.CreateVersion7() : null;

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO selecao.resultados_das_avaliacoes (id, ato_id, origem, avaliacao_id, parecer_id, convocacao_id, inscricao_id) VALUES ({Guid.CreateVersion7()}, {ato.Id}, {origem}, {Valor("avaliacao")}, {Valor("parecer")}, {Valor("convocacao")}, {Valor("inscricao")})"),
            restricao);
    }

    [Fact]
    public async Task Incluir_ParecerDeOutraAvaliacao_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AvaliacaoDaConvocacao avaliacao = await EncaminhamentosDeTeste.GravarUmAsync(cenario);
        ParecerDaBanca deOutra = await (await CadastroComParecerDeTeste.IncluirAsync(cenario)).ConcluirEGravarAsync();
        AtoDoProcesso ato = (await DaAvaliacaoAsync(cenario, avaliacao)).Preliminar();
        await GravarAsync(cenario, ato);

        await ConferirRecusaAsync(() => InserirComParecerAsync(cenario, ato, avaliacao, deOutra), "fk_resultados_das_avaliacoes_parecer");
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

        AtoDoProcesso ato = (await DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();
        await GravarAsync(cenario, ato);

        await ConferirRecusaAsync(() => InserirComParecerAsync(cenario, ato, cadastro.Avaliacao, anterior),
            "ck_resultados_das_avaliacoes_parecer_vigente");
    }

    [Theory]
    [InlineData("UPDATE selecao.resultados_das_avaliacoes SET id = id")]
    [InlineData("DELETE FROM selecao.resultados_das_avaliacoes")]
    [InlineData("TRUNCATE selecao.resultados_das_avaliacoes")]
    public async Task Alterar_ResultadoPublicado_Recusa(string sql)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();
        await GravarAsync(cenario, ato, ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, await EncaminhamentosDeTeste.ConvocarAsync(cenario)));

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

        await ConferirRecusaAsync(() => cenario.Contexto.Database.ExecuteSqlAsync(
            $"UPDATE selecao.avaliacoes_da_convocacao SET encaminhamento_id = {outro} WHERE id = {avaliacao.Id}"),
            "ck_avaliacoes_da_convocacao_encaminhamento");
    }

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

    private static Task<int> InserirComParecerAsync(
        CenarioDeDesignacaoParaAutorizacao cenario, AtoDoProcesso ato, AvaliacaoDaConvocacao avaliacao, ParecerDaBanca parecer) =>
        cenario.Contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO selecao.resultados_das_avaliacoes (id, ato_id, avaliacao_id, origem, parecer_id) VALUES ({Guid.CreateVersion7()}, {ato.Id}, {avaliacao.Id}, 'PARECER', {parecer.Id})");

    private async Task<List<ResultadoDaAvaliacao>> LerAsync(Guid avaliacaoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.ResultadosDasAvaliacoes.AsNoTracking().Where(r => r.AvaliacaoId == avaliacaoId).ToListAsync();
    }

    private static ResultadoDaAvaliacao DoParecerQueVale(AtoDoProcesso ato, CadastroComParecerDeTeste cadastro) =>
        ResultadoDaAvaliacao.DoParecerVigente(ato.Id, cadastro.Avaliacao.Id, cadastro.Avaliacao.ParecerVigenteId!.Value);
}
