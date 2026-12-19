namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Testes.Compartilhado.ArquivoDoInepSintetico;

[Collection(CascadingCollection.Name)]
public sealed class RecusasEProtecaoDaDecisaoDoConflitoTests(CascadingFixture fixture)
{
    private const string Justificativa = "A escolha corresponde ao documento apresentado pela pessoa candidata.";

    [Fact]
    public async Task Decidir_OcorrenciaDeOutroProcesso_RecusaSemGravar()
    {
        (Cenario primeiro, Guid ocorrencia) = await PrepararConflitoAsync();
        Cenario segundo = await new ApoioDaImportacaoDeNotasDeTeste(fixture).NovoCenarioAsync(0);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, segundo, ocorrencia, segundo.Processo.OfertaTecnologicaId);
        await ConferirConflitoNaoEncontradoAsync(resposta);
        (await ContarDecisoesAsync(ocorrencia)).Should().Be(0);
    }

    [Fact]
    public async Task Decidir_CursoQueNaoPertenceAoConflito_RecusaSemGravar()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, Guid.CreateVersion7());
        await ConferirConflitoNaoEncontradoAsync(resposta);
        (await ContarDecisoesAsync(ocorrencia)).Should().Be(0);
    }

    [Fact]
    public async Task Decidir_EscolhaValida_NaoRegistraDadosPessoaisNemJustificativaNosLogs()
    {
        (Cenario cenario, Guid ocorrencia) = await PrepararConflitoAsync();
        LogsCapturados logs = new();
        await using WebApplicationFactory<HostAssemblyMarker> aplicacao = fixture.Factory.WithWebHostBuilder(
            construtor => construtor.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(logs)))));
        using HttpClient cliente = aplicacao.CreateClient();
        using HttpResponseMessage resposta = await DecidirAsync(cliente, cenario, ocorrencia, cenario.Processo.OfertaTecnologicaId);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        string mensagens = string.Join('\n', logs.Mensagens);
        mensagens.Should().NotBeEmpty().And.NotContain(Justificativa).And.NotContain(NumeroDeInscricao(1));
        mensagens.Should().NotContain(PersonasDeTeste.Candidatas[0].Cpf);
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

    private async Task<int> ContarDecisoesAsync(Guid ocorrencia)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await banco.Set<DecisaoDoConflitoDoInep>().CountAsync(decisao => decisao.OcorrenciaId == ocorrencia);
    }

    private static async Task<HttpResponseMessage> DecidirAsync(HttpClient cliente, Cenario cenario, Guid ocorrencia, Guid curso)
    {
        string rota = $"{Rota(cenario)}/{ocorrencia}/cursos/{curso}/decisoes";
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, rota, JsonContent.Create(new { numeroDaLinha = 1, justificativa = Justificativa }));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        return await cliente.SendAsync(pedido);
    }

    private static async Task ConferirConflitoNaoEncontradoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
        (await CodigoAsync(resposta)).Should().Be("uniplus.selecao.notas_do_enem.conflito_nao_encontrado");
    }

    private static string Rota(Cenario cenario) => cenario.Base.Replace("/lotes-de-notas", "/conflitos", StringComparison.Ordinal);
}
