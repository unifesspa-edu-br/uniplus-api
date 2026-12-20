namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class DecisoesDoConflitoDoInepEndpointTests(CascadingFixture fixture)
{
    private const string Justificativa = "A nota escolhida corresponde ao documento apresentado.";

    [Fact]
    public async Task Decidir_EscolhaValida_GravaJustificativaCifradaEAutoria()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        DateTimeOffset antes = DateTimeOffset.UtcNow.AddSeconds(-1);
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        using JsonDocument documento = await LerAsync(resposta);
        DecisaoDoConflitoDoInep decisao = (await DecisoesAsync(ocorrencia)).Single();
        documento.RootElement.GetProperty("id").GetGuid().Should().Be(decisao.Id);
        documento.RootElement.GetProperty("numeroDaLinha").GetInt32().Should().Be(1);
        decisao.DecididoPor.Should().NotBeNullOrWhiteSpace();
        decisao.DecididoEm.Should().BeOnOrAfter(antes).And.BeOnOrBefore(DateTimeOffset.UtcNow.AddSeconds(1));
        Encoding.UTF8.GetString(decisao.Justificativa.ParaBytes()).Should().NotContain(Justificativa);
    }

    [Fact]
    public async Task Decidir_SegundaEscolha_ConservaHistoricoEConsultaSomenteAVigente()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage primeira = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        using HttpResponseMessage segunda = await DecidirAsync(cliente, cenario, ocorrencia, 2, Justificativa, Guid.NewGuid().ToString());
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.OK, await segunda.Content.ReadAsStringAsync());
        using JsonDocument anterior = await LerAsync(primeira);
        using JsonDocument atual = await LerAsync(segunda);
        List<DecisaoDoConflitoDoInep> decisoes = await DecisoesAsync(ocorrencia);
        decisoes.Should().HaveCount(2);
        decisoes.Single(d => d.Id == atual.RootElement.GetProperty("id").GetGuid()).SubstituiId.Should().Be(anterior.RootElement.GetProperty("id").GetGuid());
        await ConferirConsultaAsync(cliente, cenario, ocorrencia, atual.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Decidir_MesmaLinhaEJustificativa_RecusaRepeticao()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage primeira = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        using HttpResponseMessage repetida = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        await ConferirRecusaAsync(repetida, HttpStatusCode.UnprocessableEntity, "escolha_repetida");
        (await DecisoesAsync(ocorrencia)).Should().ContainSingle();
    }

    [Fact]
    public async Task Decidir_MesmaChaveEMesmoCorpo_DevolveRespostaSemOutraGravacao()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, chave);
        using HttpResponseMessage repetida = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, chave);
        primeira.StatusCode.Should().Be(HttpStatusCode.OK, await primeira.Content.ReadAsStringAsync());
        repetida.StatusCode.Should().Be(HttpStatusCode.OK, await repetida.Content.ReadAsStringAsync());
        (await repetida.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await DecisoesAsync(ocorrencia)).Should().ContainSingle();
    }

    [Fact]
    public async Task Decidir_SemChaveDeIdempotencia_RecusaSemGravar()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, null);
        resposta.IsSuccessStatusCode.Should().BeFalse();
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_LinhaForaDoConflito_RecusaSemGravar()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, 99, Justificativa, Guid.NewGuid().ToString());
        await ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "linha_fora_do_conflito");
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_LinhaEliminadaNoCurso_Recusa422SemGravar()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync(comEliminacao: true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        await ConferirRecusaAsync(resposta, HttpStatusCode.UnprocessableEntity, "linha_eliminada_no_curso");
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_OcorrenciaInexistente_RecusaSemGravar()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        Guid ocorrencia = Guid.CreateVersion7();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, 1, Justificativa, Guid.NewGuid().ToString());
        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "conflito_nao_encontrado");
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    private async Task<(Cenario, Guid)> PrepararConflitoAsync(bool comEliminacao = false)
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync([0], [], comEliminacao: comEliminacao);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([comEliminacao ? Linha(Pessoas[0], 1, ["100", "100", "100", "100", "100"]) : Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, arquivo);
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, Rota(cenario));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        return (cenario, documento.RootElement.EnumerateArray().Single().GetProperty("ocorrenciaId").GetGuid());
    }

    private async Task<List<DecisaoDoConflitoDoInep>> DecisoesAsync(Guid ocorrencia)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.Set<DecisaoDoConflitoDoInep>().AsNoTracking().Where(d => d.OcorrenciaId == ocorrencia).ToListAsync();
    }

    private static async Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, int linha, string justificativa, string? chave)
    {
        string rota = $"{Rota(cenario)}/{ocorrencia}/cursos/{cenario.Processo.OfertaTecnologicaId}/decisoes";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, rota, JsonContent.Create(new { numeroDaLinha = linha, justificativa }));
        if (chave is not null) pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        return await cliente.SendAsync(pedido);
    }

    private static async Task ConferirConsultaAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, Guid decisao)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Get, $"{Rota(cenario)}/{ocorrencia}");
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        using JsonDocument documento = await LerAsync(resposta);
        JsonElement curso = documento.RootElement.GetProperty("cursos").EnumerateArray().Single(c => c.GetProperty("ofertaCursoId").GetGuid() == cenario.Processo.OfertaTecnologicaId);
        curso.GetProperty("decisaoVigente").GetProperty("id").GetGuid().Should().Be(decisao);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode estado, string codigo)
    {
        resposta.StatusCode.Should().Be(estado, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be($"uniplus.selecao.notas_do_enem.{codigo}");
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
