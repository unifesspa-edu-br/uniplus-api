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

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class ConcorrenciaEAutorizacaoDaDecisaoDoConflitoTests(CascadingFixture fixture)
{
    private const string Justificativa = "A escolha corresponde ao documento apresentado.";

    [Fact]
    public async Task Decidir_DuasEscolhasSimultaneas_MantemUmaDecisaoVigente()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        HttpResponseMessage[] respostas = await Task.WhenAll(DecidirAsync(cliente, RotaDaDecisao(cenario, ocorrencia), 1),
            DecidirAsync(cliente, RotaDaDecisao(cenario, ocorrencia), 2));
        try
        {
            foreach (HttpResponseMessage resposta in respostas) await ConferirRespostaConcorrenteAsync(resposta);
            ConferirCadeia(await DecisoesAsync(ocorrencia));
        }
        finally { foreach (HttpResponseMessage resposta in respostas) resposta.Dispose(); }
    }

    [Fact]
    public async Task Decidir_SemAutenticacao_RecusaSemGravar()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, RotaDaDecisao(cenario, ocorrencia),
            JsonContent.Create(new { numeroDaLinha = 1, justificativa = Justificativa }), papel: null);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Decidir_ProcessoOuEtapaInexistente_RecusaSemGravar(bool processo)
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        string original = processo ? cenario.Processo.ProcessoId.ToString() : cenario.Processo.EtapaDoEnemId.ToString();
        string rota = RotaDaDecisao(cenario, ocorrencia).Replace(original, Guid.NewGuid().ToString(), StringComparison.Ordinal);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, rota, 1);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    [Fact]
    public async Task Decidir_JustificativaInvalidaEImportacaoSuperada_DevolveRecusasEmOrdem()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage importacao = await ImportarAsync(cliente, cenario, Arquivo(0));
        importacao.StatusCode.Should().Be(HttpStatusCode.Created, await importacao.Content.ReadAsStringAsync());
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, RotaDaDecisao(cenario, ocorrencia),
            JsonContent.Create(new { numeroDaLinha = 1, justificativa = new string('a', 501) }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        await ConferirRecusasAsync(resposta);
        (await DecisoesAsync(ocorrencia)).Should().BeEmpty();
    }

    private static async Task ConferirRecusasAsync(HttpResponseMessage resposta)
    {
        using JsonDocument documento = await LerAsync(resposta);
        string?[] codigos = [.. documento.RootElement.GetProperty("errors").EnumerateArray().Select(erro => erro.GetProperty("code").GetString())];
        codigos.Should().Equal("uniplus.selecao.notas_do_enem.justificativa_da_escolha_invalida",
            "uniplus.selecao.notas_do_enem.conflito_de_importacao_que_nao_vale");
    }

    private async Task<(Cenario, Guid)> PrepararConflitoAsync()
    {
        Cenario cenario = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        byte[] arquivo = Bytes([Linha(Pessoas[0], 1), Linha(Pessoas[0], 1, ["700", "700", "700", "700", "700"])]);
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
        return await banco.Set<DecisaoDoConflitoDoInep>().AsNoTracking().Where(decisao => decisao.OcorrenciaId == ocorrencia).ToListAsync();
    }

    private static async Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, string rota, int linha)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, rota, JsonContent.Create(new { numeroDaLinha = linha, justificativa = Justificativa }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private static async Task ConferirRespostaConcorrenteAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.Conflict);
        if (resposta.StatusCode == HttpStatusCode.Conflict)
            (await CodigoAsync(resposta)).Should().Be("uniplus.concorrencia.conflito");
    }

    private static void ConferirCadeia(List<DecisaoDoConflitoDoInep> decisoes)
    {
        decisoes.Count(decisao => !decisoes.Any(outra => outra.SubstituiId == decisao.Id)).Should().Be(1);
        decisoes.Where(decisao => decisao.SubstituiId.HasValue).GroupBy(decisao => decisao.SubstituiId)
            .Should().OnlyContain(grupo => grupo.Count() == 1);
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);

    private static string RotaDaDecisao(Cenario cenario, Guid ocorrencia) =>
        $"{Rota(cenario)}/{ocorrencia}/cursos/{cenario.Processo.OfertaTecnologicaId}/decisoes";
}
