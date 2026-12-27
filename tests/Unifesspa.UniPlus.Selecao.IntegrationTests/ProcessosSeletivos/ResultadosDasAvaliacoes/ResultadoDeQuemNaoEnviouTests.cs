namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ResultadosDasAvaliacoes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static PublicacaoDoPreliminarDeTeste;
using static RecusaDoResultadoDeTeste;

public sealed class ResultadoDeQuemNaoEnviouTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task Publicar_ConvocadoSemEncaminhamento_GravaAConvocacaoEAInscricao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();

        await GravarAsync(cenario, ato, ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, convocacao));

        ResultadoDaAvaliacao lido = (await LerAsync(convocacao.Id)).Should().ContainSingle().Subject;
        (lido.AtoId, lido.Origem, lido.InscricaoId).Should().Be((ato.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, convocacao.InscricaoId));
        (lido.AvaliacaoId, lido.ParecerId).Should().Be((null, null));
    }

    [Fact]
    public async Task Publicar_NovoCiclo_GravaAFaltaDeEnvioDeNovo()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        PublicacaoDoPreliminarDeTeste publicacao = await SemEncaminhamentoAsync(cenario);
        AtoDoProcesso primeiro = publicacao.Preliminar();
        AtoDoProcesso segundo = publicacao.SegundoCiclo(primeiro);

        await GravarAsync(cenario, primeiro, ResultadoDaAvaliacao.DeQuemNaoEnviou(primeiro.Id, convocacao));
        await GravarAsync(cenario, segundo, ResultadoDaAvaliacao.DeQuemNaoEnviou(segundo.Id, convocacao));

        (await LerAsync(convocacao.Id)).Select(static r => r.AtoId).Should().BeEquivalentTo([primeiro.Id, segundo.Id]);
    }

    [Theory]
    [InlineData("porBanca")]
    [InlineData("semChamada")]
    [InlineData("definitivo")]
    [InlineData("errata")]
    public async Task Publicar_AtoQueNaoEOPreliminarDeTodasAsBancas_Recusa(string caso)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        PublicacaoDoPreliminarDeTeste publicacao = await SemEncaminhamentoAsync(cenario);
        AtoDoProcesso preliminar = publicacao.Preliminar();
        await GravarAsync(cenario, preliminar);
        AtoDoProcesso ato = AtoQueNaoEOPreliminarDeTodasAsBancas(caso, publicacao, preliminar, cenario.Banca.BancaId);

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, convocacao)),
            "ck_resultados_das_avaliacoes_publicacao");
    }

    [Fact]
    public async Task Publicar_InscricaoDeOutroProcesso_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await using CenarioDeDesignacaoParaAutorizacao outroProcesso = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada deOutro = await EncaminhamentosDeTeste.ConvocarAsync(outroProcesso);
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, deOutro)),
            "ck_resultados_das_avaliacoes_publicacao");
    }

    [Fact]
    public async Task Publicar_InscricaoInexistente_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada inexistente = new(Guid.CreateVersion7(), Guid.CreateVersion7(), "AC");
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, inexistente)),
            "fk_resultados_das_avaliacoes_inscricao");
    }

    [Fact]
    public async Task Publicar_AMesmaConvocacaoDuasVezes_Recusa()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        ConvocacaoDaChamada convocacao = await EncaminhamentosDeTeste.ConvocarAsync(cenario);
        AtoDoProcesso ato = (await SemEncaminhamentoAsync(cenario)).Preliminar();
        ResultadoDaAvaliacao[] repetidos =
            [ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, convocacao), ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, convocacao)];

        await ConferirRecusaAsync(() => GravarAsync(cenario, ato, repetidos), "ux_resultados_das_avaliacoes_ato_convocacao");
    }

    // Cada tipo é gravado por último uma vez, já com o outro confirmado, para provar a conferência dos dois lados.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Publicar_AMesmaConvocacaoComParecerESemEnvio_Recusa(bool faltaDeEnvioPorUltimo)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        CadastroComParecerDeTeste cadastro = await CadastroComParecerDeTeste.IncluirAsync(cenario);
        await cadastro.ConcluirEGravarAsync();
        AtoDoProcesso ato = (await DaAvaliacaoAsync(cenario, cadastro.Avaliacao)).Preliminar();
        ResultadoDaAvaliacao comParecer = ResultadoDaAvaliacao.DoParecerVigente(ato.Id, cadastro.Avaliacao.Id, cadastro.Avaliacao.ParecerVigenteId!.Value);
        ResultadoDaAvaliacao semEnvio = ResultadoDaAvaliacao.DeQuemNaoEnviou(ato.Id, ConvocacaoDa(cenario, cadastro.Avaliacao));
        await GravarAsync(cenario, ato, faltaDeEnvioPorUltimo ? comParecer : semEnvio);

        await ConferirRecusaAsync(() => InserirAsync(cenario, faltaDeEnvioPorUltimo ? semEnvio : comParecer),
            "ck_resultados_das_avaliacoes_tipo_unico");
    }

    private static ConvocacaoDaChamada ConvocacaoDa(CenarioDeDesignacaoParaAutorizacao cenario, AvaliacaoDaConvocacao avaliacao)
    {
        EncaminhamentoDaConvocacao encaminhamento = EncaminhamentoDa(cenario, avaliacao);
        return new(encaminhamento.ConvocacaoId, encaminhamento.InscricaoId, encaminhamento.ModalidadeDeOrigemCodigo);
    }

    private static Task<int> InserirAsync(CenarioDeDesignacaoParaAutorizacao cenario, ResultadoDaAvaliacao resultado)
    {
        cenario.Contexto.Add(resultado);
        return cenario.Contexto.SaveChangesAsync();
    }

    private static AtoDoProcesso AtoQueNaoEOPreliminarDeTodasAsBancas(
        string caso, PublicacaoDoPreliminarDeTeste publicacao, AtoDoProcesso preliminar, Guid banca) =>
        caso switch
        {
            "porBanca" => publicacao.Preliminar(banca: banca),
            "semChamada" => publicacao.SemChamada(),
            "definitivo" => publicacao.Definitivo(preliminar),
            _ => publicacao.Errata(preliminar),
        };

    private async Task<List<ResultadoDaAvaliacao>> LerAsync(Guid convocacaoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.ResultadosDasAvaliacoes.AsNoTracking().Where(r => r.ConvocacaoId == convocacaoId).ToListAsync();
    }
}
