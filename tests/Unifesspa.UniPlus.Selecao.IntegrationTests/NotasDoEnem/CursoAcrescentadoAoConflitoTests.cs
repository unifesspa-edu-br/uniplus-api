namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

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
        documento.RootElement.GetProperty("pendente").GetBoolean().Should().BeTrue();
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
        documento.RootElement.GetProperty("pendente").GetBoolean().Should().BeFalse();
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

    private static JsonElement Curso(JsonDocument documento, Cenario cenario) => documento.RootElement.GetProperty("cursos").EnumerateArray().Single(c => c.GetProperty("ofertaCursoId").GetGuid() == cenario.Processo.OfertaHumanisticaId);
    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
