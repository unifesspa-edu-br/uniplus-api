namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class CursoAcrescentadoAoConflitoTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_CursoAcrescentado_ApresentaValoresEPendencia()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using JsonDocument documento = await ConsultarAsync(cliente, cenario, ocorrencia);
        documento.RootElement.GetProperty("situacao").GetProperty("pendente").GetBoolean().Should().BeTrue();
        Curso(documento, cenario).GetProperty("valoresDasLinhas").GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task Decidir_CursoAcrescentado_GravaAvaliacaoESubstituiDecisao()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        Guid primeira = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, "Primeira escolha conforme o documento apresentado.");
        await ConferirAvaliacoesAsync(cenario, ocorrencia, 1);
        Guid segunda = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, "Outra justificativa conforme o documento apresentado.");
        await ConferirSubstituicaoAsync(ocorrencia, primeira, segunda);
        await ConferirAvaliacoesAsync(cenario, ocorrencia, 1);
        using JsonDocument documento = await ConsultarAsync(cliente, cenario, ocorrencia);
        documento.RootElement.GetProperty("situacao").GetProperty("pendente").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ListarVigentes_CursoAcrescentadoDecidido_RetornaAvaliacaoDoCursoNovo()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, "Escolha conforme o documento apresentado.");
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        AvaliacaoDoConflito escolhida = await contexto.Set<AvaliacaoDoConflito>().SingleAsync(a => a.OcorrenciaId == ocorrencia && a.OfertaCursoId == cenario.Processo.OfertaHumanisticaId);
        Guid etapa = await contexto.LotesDeNotasDoEnem.Where(l => l.Ocorrencias.Any(o => o.Id == ocorrencia)).Select(l => l.EtapaProcessoId).SingleAsync();
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(escopo.ServiceProvider, contexto, cenario, etapa, [cenario.Inscricoes[0]]);
        resultado.Should().HaveCount(2);
        resultado.Should().Contain(a => a.OfertaCursoId == cenario.Processo.OfertaTecnologicaId);
        await ConferirNotaEscolhidaAsync(contexto, resultado.Single(a => a.OfertaCursoId == cenario.Processo.OfertaHumanisticaId), escolhida);
    }

    private static async Task ConferirNotaEscolhidaAsync(UniPlusDbContext contexto, AvaliacaoVigente resultado, AvaliacaoDoConflito escolhida)
    {
        NotaDaLinhaDoConflito[] notas = await contexto.Set<NotaDaLinhaDoConflito>().Where(n => n.LinhaDoConflitoId == escolhida.LinhaDoConflitoId).ToArrayAsync();
        resultado.Situacao.Should().Be(SituacaoDaAvaliacao.Apurada);
        resultado.Media!.SomaPonderada.Should().Be(escolhida.SomaPonderada);
        resultado.Media.SomaDosPesos.Should().Be(escolhida.SomaDosPesos);
        resultado.Areas.Select(a => a.AreaCodigo).Should().Equal(AreaDoEnem.Todas);
        resultado.Areas.Select(a => (a.Nota, a.Situacao)).Should().Equal(AreaDoEnem.Todas.Select(c => notas.Where(n => n.AreaCodigo == c).Select(n => (n.Nota, n.Situacao)).Single()));
    }

    [Fact]
    public async Task ListarVigentes_CursoAcrescentadoAlterado_NaoRetornaCursoAnterior()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, "Escolha conforme o documento apresentado.");
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid etapa = await contexto.LotesDeNotasDoEnem.Where(l => l.Ocorrencias.Any(o => o.Id == ocorrencia)).Select(l => l.EtapaProcessoId).SingleAsync();
        await contexto.Set<InscricaoRecord>().Where(i => i.Id == cenario.Inscricoes[0]).ExecuteUpdateAsync(i => i.SetProperty(r => r.OfertaCursoSegundaOpcaoId, (Guid?)null));
        IReadOnlyList<AvaliacaoVigente> resultado = await ListarAsync(escopo.ServiceProvider, contexto, cenario, etapa, [cenario.Inscricoes[0]]);
        resultado.Should().NotContain(a => a.OfertaCursoId == cenario.Processo.OfertaHumanisticaId);
    }

    [Fact]
    public async Task ListarVigentes_EtapaOuInscricaoDiferente_NaoRetornaDecisao()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaHumanisticaId, "Escolha conforme o documento apresentado.");
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid etapa = await contexto.LotesDeNotasDoEnem.Where(l => l.Ocorrencias.Any(o => o.Id == ocorrencia)).Select(l => l.EtapaProcessoId).SingleAsync();
        (await ListarAsync(escopo.ServiceProvider, contexto, cenario, Guid.NewGuid(), [cenario.Inscricoes[0]])).Should().BeEmpty();
        (await ListarAsync(escopo.ServiceProvider, contexto, cenario, etapa, [Guid.NewGuid()])).Should().BeEmpty();
    }

    private static async Task<IReadOnlyList<AvaliacaoVigente>> ListarAsync(
        IServiceProvider servicos, UniPlusDbContext contexto, Cenario cenario, Guid etapa, Guid[] inscricoes)
    {
        int numero = await contexto.CertamesDivulgados.Where(c => c.Id == cenario.Processo.ProcessoId)
            .Select(c => c.NumeroVersao).SingleAsync();
        VersaoConfiguracao versao = await contexto.VersoesConfiguracao.SingleAsync(v =>
            v.ProcessoSeletivoId == cenario.Processo.ProcessoId && v.NumeroVersao == numero);
        Result<EnvelopeReidratado> configuracao = servicos.GetRequiredService<IRegistroCodecsEnvelope>().Reidratar(versao);
        configuracao.IsSuccess.Should().BeTrue(configuracao.Error?.Message);
        return (await servicos.GetRequiredService<AvaliacoesVigentesDaEtapa>().ListarAsync(
            configuracao.Value!.Configuracao, cenario.Processo.ProcessoId, etapa, inscricoes)).Avaliacoes;
    }

    private async Task<(Cenario, Guid)> PrepararAsync()
    {
        (Cenario cenario, Guid ocorrencia) = await ApoioDoConflito.PrepararConflitoAsync(fixture, semSegundaOpcao: true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId, "Escolha conforme o documento apresentado.");
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Inscricoes.Where(i => i.Id == cenario.Inscricoes[0]).ExecuteUpdateAsync(s => s.SetProperty(i => i.OfertaCursoSegundaOpcaoId, cenario.Processo.OfertaHumanisticaId));
        return (cenario, ocorrencia);
    }

    private static async Task<Guid> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, Guid curso, string justificativa)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, $"{Rota(cenario)}/{ocorrencia}/cursos/{curso}/decisoes", JsonContent.Create(new { numeroDaLinha = 1, justificativa }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return documento.RootElement.GetProperty("id").GetGuid();
    }

    private async Task ConferirAvaliacoesAsync(Cenario cenario, Guid ocorrencia, int quantidade)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<AvaliacaoDoConflito> avaliacoes = await banco.Set<AvaliacaoDoConflito>().Where(a => a.OcorrenciaId == ocorrencia && a.OfertaCursoId == cenario.Processo.OfertaHumanisticaId).ToListAsync();
        avaliacoes.Should().HaveCount(quantidade);
        avaliacoes.Select(a => a.LinhaDoConflitoId).Should().OnlyHaveUniqueItems();
    }

    private async Task ConferirSubstituicaoAsync(Guid ocorrencia, Guid primeira, Guid segunda)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        DecisaoDoConflitoDoInep decisao = await banco.Set<DecisaoDoConflitoDoInep>().SingleAsync(d => d.OcorrenciaId == ocorrencia && d.Id == segunda);
        decisao.SubstituiId.Should().Be(primeira);
    }

    private static async Task<JsonDocument> ConsultarAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, $"{Rota(cenario)}/{ocorrencia}");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return await LerAsync(resposta);
    }

    private static JsonElement Curso(JsonDocument documento, Cenario cenario) => documento.RootElement.GetProperty("cursos").EnumerateArray().Single(c => c.GetProperty("oferta").GetProperty("id").GetGuid() == cenario.Processo.OfertaHumanisticaId);
    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
