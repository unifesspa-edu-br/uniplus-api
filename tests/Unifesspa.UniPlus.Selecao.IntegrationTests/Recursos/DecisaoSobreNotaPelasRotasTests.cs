namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisaoSobreNotaPelasRotasTests(CascadingFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, ApoioDoCalculoPelaRota.Marlene);

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Propor_ComNotasPelaRota_GravaAProposta()
    {
        (CenarioDaVotacaoPelaApi preparado, _) = await PrepararAsync();
        await using CenarioDaVotacaoPelaApi cenario = preparado;
        JsonElement consulta = await CenarioDaVotacaoPelaApi.LerAsync(cenario.ConsultarAsync(cenario.Presidencia), HttpStatusCode.OK);
        JsonElement edicao = consulta.GetProperty("edicoesDoEnemQueAceitamNota").EnumerateArray().Single();
        edicao.GetProperty("codigo").GetString().Should().Be(ProcessoDoEnemPublicadoDeTeste.Edicao);
        edicao.GetProperty("exigeAsCincoAreas").GetBoolean().Should().BeFalse();
        using HttpResponseMessage resposta = await ProporNotasAsync(cenario, 900m);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        PropostaDoJulgamento proposta = await cenario.PropostaGravadaAsync();
        proposta.ItemMelhora.Should().BeTrue();
        proposta.Notas.Select(n => (n.EdicaoCodigo, n.AreaCodigo, n.Nota)).Should().BeEquivalentTo(
            AreaDoEnem.Todas.Select(area => (ProcessoDoEnemPublicadoDeTeste.Edicao, area, 900m)));
    }

    [Fact]
    public async Task DecidirFavoravel_ComNotaMaior_GravaANotaDoRecurso()
    {
        (CenarioDaVotacaoPelaApi preparado, Guid etapa) = await PrepararAsync();
        await using CenarioDaVotacaoPelaApi cenario = preparado;
        Guid proposta = await ProporNotasRegistradasAsync(cenario, 900m);
        Guid decisao = await DecidirPelasRotasAsync(cenario, proposta, SentidoDoMotivo.Favoravel);
        await ConferirEfeitosAsync(cenario, decisao, avaliacoes: 1, origens: 5, processadas: 1);
        IReadOnlyList<LancamentoVigente> notas = await LerNotasAsync(cenario, etapa);
        notas.Select(n => (n.EdicaoCodigo, n.ItemCodigo, n.Nota)).Should().BeEquivalentTo(
            AreaDoEnem.Todas.Select(area => ("2025", area, 900m)));
    }

    [Fact]
    public async Task DecidirDesfavoravel_RegistraComoProcessadaSemGravarNota()
    {
        (CenarioDaVotacaoPelaApi preparado, Guid etapa) = await PrepararAsync();
        await using CenarioDaVotacaoPelaApi cenario = preparado;
        Guid proposta = await ProporNotasRegistradasAsync(cenario, 900m);
        IReadOnlyList<LancamentoVigente> antes = await LerNotasAsync(cenario, etapa);
        Guid decisao = await DecidirPelasRotasAsync(cenario, proposta, SentidoDoMotivo.Desfavoravel);
        await ConferirEfeitosAsync(cenario, decisao, avaliacoes: 0, origens: 0, processadas: 1);
        (await LerNotasAsync(cenario, etapa)).Should().BeEquivalentTo(antes);
    }

    [Fact]
    public async Task DecidirFavoravel_SemMelhora_RecusaSemMensagemESemNota()
    {
        (CenarioDaVotacaoPelaApi preparado, Guid etapa) = await PrepararAsync();
        await using CenarioDaVotacaoPelaApi cenario = preparado;
        Guid proposta = await ProporNotasRegistradasAsync(cenario, 100m);
        (await cenario.PropostaGravadaAsync()).ItemMelhora.Should().BeFalse();
        IReadOnlyList<LancamentoVigente> antes = await LerNotasAsync(cenario, etapa);
        await RecusarDecisaoSemMelhoraAsync(cenario, proposta);
        (await cenario.JulgamentoGravadoAsync()).Decisao.Should().BeNull();
        (await LerNotasAsync(cenario, etapa)).Should().BeEquivalentTo(antes);
        await ConferirAusenciaDeOrigensAsync(cenario);
        (await MensagensGravadasAsync(cenario.Julgamento.Id)).Should().Be(0, "a decisão recusada não deixa mensagem para envio posterior");
    }

    private async Task<(CenarioDaVotacaoPelaApi Cenario, Guid Etapa)> PrepararAsync()
    {
        ApoioDaImportacaoDeNotasDeTeste.Cenario notas = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasImportadasAsync();
        CenarioDeDesignacaoParaAutorizacao processo = await CenarioDeDesignacaoParaAutorizacao.DoProcessoPublicadoAsync(
            CenarioDeDesignacaoParaAutorizacao.CriarContexto(fixture.ConnectionString), notas.Processo.ProcessoId);
        return (await CenarioDaVotacaoPelaApi.DaInscricaoAsync(fixture, processo, notas.Inscricoes[1]), notas.Processo.EtapaDoEnemId);
    }

    private static async Task<Guid> ProporNotasRegistradasAsync(CenarioDaVotacaoPelaApi cenario, decimal nota)
    {
        using HttpResponseMessage resposta = await ProporNotasAsync(cenario, nota);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return (await cenario.PropostaGravadaAsync()).Id;
    }

    private async Task<Guid> DecidirPelasRotasAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta, SentidoDoMotivo sentido)
    {
        await cenario.VotarEEncerrarAsync(proposta, sentido == SentidoDoMotivo.Favoravel ? "FAVORAVEL" : "DESFAVORAVEL");
        Guid motivo = await cenario.EscolherMotivoAsync(sentido);
        await EsperaPelaDecisaoSobreNota.ConsumindoAsync(fixture.Factory, cenario.Julgamento.Id, async () =>
        {
            await CenarioDaVotacaoPelaApi.LerAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo), HttpStatusCode.Created);
        });
        return (await cenario.JulgamentoGravadoAsync()).Decisao!.Id;
    }

    private async Task RecusarDecisaoSemMelhoraAsync(CenarioDaVotacaoPelaApi cenario, Guid proposta)
    {
        await cenario.VotarEEncerrarAsync(proposta, "FAVORAVEL");
        Guid motivo = await cenario.EscolherMotivoAsync(SentidoDoMotivo.Favoravel);
        await EsperaPelaDecisaoSobreNota.SemMensagemAsync(fixture.Factory, cenario.Julgamento.Id, () =>
            CenarioDaVotacaoPelaApi.ExigirRecusaAsync(cenario.DecidirAsync(cenario.Presidencia, proposta, motivo),
                HttpStatusCode.UnprocessableEntity, JulgamentoDeRecursoErrorCodes.DeferimentoSemMelhora));
    }

    private async Task<IReadOnlyList<LancamentoVigente>> LerNotasAsync(CenarioDaVotacaoPelaApi cenario, Guid etapa)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IReadOnlyList<LancamentoVigente> notas = await escopo.ServiceProvider.GetRequiredService<ILancamentosDeNotaReader>()
            .ListarVigentesAsync(etapa, [cenario.Julgamento.InscricaoId]);
        notas.Should().HaveCount(5);
        return notas;
    }

    private async Task ConferirEfeitosAsync(CenarioDaVotacaoPelaApi cenario, Guid decisao, int avaliacoes, int origens, int processadas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        IServiceProvider servicos = escopo.ServiceProvider;
        UniPlusDbContext banco = servicos.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<AvaliacaoDaEtapa>().CountAsync(a => a.DecisaoId == decisao)).Should().Be(avaliacoes);
        List<OrigemDeDecisaoDeRecursoDaNota> registros = await banco.Set<OrigemDeDecisaoDeRecursoDaNota>()
            .Where(o => o.DecisaoId == decisao).ToListAsync();
        registros.Should().HaveCount(origens);
        if (origens == 5) { registros.Select(o => o.ItemCodigo).Should().BeEquivalentTo(AreaDoEnem.Todas); }
        (await banco.Set<DecisaoComNotaProcessada>().CountAsync(p => p.DecisaoId == decisao)).Should().Be(processadas);
        (await servicos.GetRequiredService<ILeitorDasCorrecoesDoRecurso>()
            .ContarPorAplicarAsync(cenario.Processo.ProcessoId, default)).Should().Be(0);
    }

    private async Task ConferirAusenciaDeOrigensAsync(CenarioDaVotacaoPelaApi cenario)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Set<OrigemDeDecisaoDeRecursoDaNota>()
            .CountAsync(o => o.InscricaoId == cenario.Julgamento.InscricaoId)).Should().Be(0);
    }

    // As tabelas por onde a mensagem passa: a de saída, a de entrada, a fila das decisões e as novas tentativas dela.
    private Task<int> MensagensGravadasAsync(Guid julgamento) =>
        EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, db => db.Database.SqlQuery<int>($"""
            SELECT count(*)::int AS "Value" FROM (
                SELECT body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT body FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT body FROM wolverine_queues.wolverine_queue_selecao_decisoes_recurso_nota
                UNION ALL SELECT body FROM wolverine_queues.wolverine_queue_selecao_decisoes_recurso_nota_scheduled) gravadas
            WHERE position(convert_to({julgamento.ToString("D")}, 'UTF8') in body) > 0
            """).SingleAsync());

    private static Task<HttpResponseMessage> ProporNotasAsync(CenarioDaVotacaoPelaApi cenario, decimal nota) =>
        cenario.RegistrarPropostaAsync(cenario.Presidencia, new
        {
            notas = AreaDoEnem.Todas.Select(area => new { edicaoCodigo = ProcessoDoEnemPublicadoDeTeste.Edicao, areaCodigo = area, nota, situacao = "PRESENTE" }),
        });
}
