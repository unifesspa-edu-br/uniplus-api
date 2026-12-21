namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using Application.Commands.ProcessosSeletivos;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.Events;

using Microsoft.AspNetCore.Mvc.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDaPublicacaoDoProcessoSeletivo;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class PublicacaoSimultaneaDoProcessoSeletivoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName =
        "Duas publicações simultâneas do mesmo processo, com chaves diferentes: uma responde 204, a outra é recusada, e só uma versão, um ato e um evento existem")]
    public async Task Publicar_DuasSimultaneas_UmaPublicacaoSemEfeitosDuplicados()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComEsperaLongaPelaTrava.Derivar(api);
        using HttpClient client = host.CreateClient();
        (Guid processoId, Guid documentoId) = await SemearAsync(api, nameof(Publicar_DuasSimultaneas_UmaPublicacaoSemEfeitosDuplicados));
        InicioSimultaneoDeTeste inicio = new(2);
        ResultadoDaPublicacao[] respostas = await Task.WhenAll(
            PublicarJuntoAsync(client, processoId, documentoId, inicio),
            PublicarJuntoAsync(client, processoId, documentoId, inicio)).WaitAsync(TimeSpan.FromSeconds(60));
        ConferirRespostas(respostas);
        await ConferirPublicacaoAsync(api, processoId);
        (await EstadoDaAnaliseDeTeste.LerAsync(fixture, processoId)).Situacao.Should().Be(nameof(SituacaoDoProcessoSeletivo.Publicado));
    }

    private static async Task<ResultadoDaPublicacao> PublicarJuntoAsync(HttpClient client, Guid processoId, Guid documentoId, InicioSimultaneoDeTeste inicio)
    {
        string chave = MakeIdempotencyKey();
        await inicio.AguardarOsOutrosAsync();
        using HttpResponseMessage resposta = await PostPublicarAsync(client, processoId, documentoId, chave);
        if (resposta.StatusCode == HttpStatusCode.NoContent)
            return new(resposta.StatusCode, null);
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return new(resposta.StatusCode, corpo.RootElement.GetProperty("code").GetString());
    }

    private static void ConferirRespostas(ResultadoDaPublicacao[] respostas)
    {
        respostas.Should().ContainSingle(r => r.Status == HttpStatusCode.NoContent);
        ResultadoDaPublicacao recusada = respostas.Single(r => r.Status != HttpStatusCode.NoContent);
        recusada.Status.Should().Be(HttpStatusCode.UnprocessableEntity);
        recusada.Codigo.Should().Be("uniplus.selecao.processo_seletivo.transicao_invalida");
    }

    private static async Task ConferirPublicacaoAsync(CascadingApiFactory api, Guid processoId)
    {
        List<VersaoConfiguracao> versoes = await EstadoDaRetificacaoNoBanco.VersoesAsync(api.Services, processoId);
        versoes.Should().ContainSingle();
        Guid atoId = versoes.Single().AtoCriadorId;
        (await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(api.Services, processoId)).Should().Be(1);
        (await EstadoDaRetificacaoNoBanco.AtoDoProcessoAsync(api.Services, atoId)).ProcessoSeletivoId.Should().Be(processoId);
        (await EstadoDaRetificacaoNoBanco.DivulgacaoAsync(api.Services, processoId)).AtoCriadorId.Should().Be(atoId);
        // Os envelopes tratados permanecem na consulta; uma duplicata acrescentaria outra linha.
        (await EstadoDaRetificacaoNoBanco.MensagensPendentesAssentadasAsync(api.Services, processoId, atoId))
            .Should().BeEquivalentTo([typeof(ProcessoPublicadoEvent).FullName, typeof(CopiarDocumentosDoAtoAoAcervo).FullName]);
    }

    private sealed record ResultadoDaPublicacao(HttpStatusCode Status, string? Codigo);
}
