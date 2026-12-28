namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;

using Outbox.Cascading;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaCorrecaoNoCalculo;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ConflitoDoInepDepoisDoRecursoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        // O servidor da fixture escuta a mesma fila e lê outra configuração: com ele parado, quem calcula é o servidor do teste.
        await EsperaPeloConsumoDaConfirmacao.ConsumidorDe(fixture.Factory).StopAndDrainAsync();
    }

    public async Task DisposeAsync() => await EsperaPeloConsumoDaConfirmacao.ConsumidorDe(fixture.Factory).StartAsync();

    [Fact(DisplayName = "A banca decide as linhas diferentes do INEP mesmo com nota de recurso e depois vale a nota do recurso")]
    public async Task Calcular_ConflitoDepoisDoRecurso_ExigeDecisaoEPreservaNotaDoRecurso()
    {
        Cenario cenario = await new ApoioDoCalculoPelaRota(fixture).PrepararComNotasAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.CriarComCicloNovo(fixture);
        await PublicarPreliminarAsync(fixture, host, cenario);
        decimal notaOriginal = (await ParticipacoesAsync(new(fixture), cenario)).Single(p => p.InscricaoId == cenario.Inscricoes[0]).NotaFinal!.Value;
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarDecisaoAsync(fixture, host, cenario, SentidoDoMotivo.Favoravel);
        await DecisaoDeRecursoSobreNotaDeTeste.ProcessarAsync(host, decisao);
        await new ApoioDaRetificacaoParaNotas(fixture).RetificarAsync(cenario);
        using HttpClient cliente = host.CreateClient();
        await ImportarConflitoAsync(cliente, cenario);
        await ConferirRecusaDaConfirmacaoAsync(cliente, cenario);
        await ConferirRecusaDoCalculoAsync(host, cenario);
        await DecidirEConfirmarAsync(host, cliente, cenario);
        await ConferirNotasAsync(host, cenario, notaOriginal);
    }

    private static async Task ImportarConflitoAsync(HttpClient cliente, Cenario cenario)
    {
        Guid envio = await cenario.GerarOutroEnvioAsync();
        byte[] arquivo = ArquivoDoInepSintetico.Bytes([ArquivoDoInepSintetico.Linha(Pessoas[0], 1),
            LinhaDaSegundaPessoa(), LinhaDaSegundaPessoa("940")]);
        using HttpResponseMessage resposta = await ApoioDoRecebimentoDeRetornoDeTeste.ImportarNaParteAsync(cliente, cenario, arquivo, envio);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaDaConfirmacaoAsync(HttpClient cliente, Cenario cenario)
    {
        using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, ConfirmacaoDaImportacaoDasNotasEndpointTests.Rota(cenario));
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        ConferirProtecao(corpo);
    }

    private static async Task ConferirRecusaDoCalculoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        using HttpResponseMessage resposta = await PedirAsync(host, cenario);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        ConferirProtecao(corpo);
        corpo.Should().Contain(CalculoDaClassificacaoErrorCodes.ImportacaoDasNotasNaoConfirmada);
    }

    private static void ConferirProtecao(string corpo)
    {
        corpo.Should().Contain(CalculoDaClassificacaoErrorCodes.ConflitoDoInepPendente);
        corpo.Should().NotContain(Pessoas[1].Nome).And.NotContain(Pessoas[1].Cpf);
        foreach (string nota in ArquivoDoInepSintetico.NotasPadrao.Concat(["500", "510", "520", "530", "540", "940"]))
            corpo.Should().NotMatchRegex($@"\b{nota}\b");
    }

    private static async Task DecidirEConfirmarAsync(WebApplicationFactory<HostAssemblyMarker> host, HttpClient cliente, Cenario cenario)
    {
        Guid ocorrencia = await ApoioDoConflito.OcorrenciaAsync(cliente, cenario);
        ocorrencia.Should().NotBeEmpty();
        using HttpResponseMessage decisao = await ApoioDoConflito.DecidirAsync(cliente, cenario, ocorrencia,
            cenario.Processo.OfertaTecnologicaId, "A linha corresponde ao documento apresentado.", linha: 2);
        decisao.StatusCode.Should().Be(HttpStatusCode.OK, await decisao.Content.ReadAsStringAsync());
        await EsperaPeloConsumoDaConfirmacao.ConsumindoAsync(host, cenario.Processo.ProcessoId, async () =>
        {
            using HttpRequestMessage pedido = Requisicao(HttpMethod.Post, ConfirmacaoDaImportacaoDasNotasEndpointTests.Rota(cenario));
            pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
            using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        });
    }

    private async Task ConferirNotasAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario, decimal notaOriginal)
    {
        ApoioDoCalculoPelaRota apoio = new(fixture);
        // A confirmação já calcula; o pedido repetido devolve esse cálculo.
        using HttpResponseMessage pedido = await PedirAsync(host, cenario);
        pedido.IsSuccessStatusCode.Should().BeTrue(await pedido.Content.ReadAsStringAsync());
        List<CalculoDaClassificacao> calculos = await apoio.GravadosAsync(cenario);
        calculos.Should().HaveCount(2);
        Guid ultimo = calculos[^1].Id;
        List<ParticipacaoNoCalculo> participacoes = await ParticipacoesAsync(apoio, cenario);
        participacoes.Single(p => p.CalculoId == ultimo && p.InscricaoId == cenario.Inscricoes[1]).NotaFinal.Should().Be(900m);
        participacoes.Single(p => p.CalculoId == ultimo && p.InscricaoId == cenario.Inscricoes[0]).NotaFinal.Should().Be(notaOriginal);
    }
}
