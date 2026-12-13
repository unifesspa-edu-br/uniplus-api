namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.PedidoDeAnaliseDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class AnaliseDaRetificacaoPersistenciaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Analisar_SemMudanca_MantemVersoesAtosSituacaoEETag()
    {
        (HttpClient client, Guid id, _) = await PublicadoAsync(fixture, nameof(Analisar_SemMudanca_MantemVersoesAtosSituacaoEETag));
        (int Versoes, int Atos, string Situacao) antes = await EstadoDaAnaliseDeTeste.LerAsync(fixture, id);
        (_, string etagAntes) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        using HttpRequestMessage pedido = await PedidoAsync(client, id);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        (await EstadoDaAnaliseDeTeste.LerAsync(fixture, id)).Should().Be(antes);
        (_, string etagDepois) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, id);
        etagDepois.Should().Be(etagAntes);
    }
}
