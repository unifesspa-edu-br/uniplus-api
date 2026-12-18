namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCronogramaDeFasesPeloEndpoint;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.CorpoDoCronogramaComMarca;

/// <summary>
/// Quem assina o documento de cada fase, na gravação do cronograma pelo HTTP contra Postgres real: a lista gravada volta na leitura
/// do processo na ordem enviada, devolvê-la mantém os assinantes, omiti-la os retira, e a pessoa fora do cadastro é recusada (422)
/// na posição dela.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class AssinantesNoCronogramaPeloEndpointTests(CascadingFixture fixture)
{
    private const string ContaA = "conta-ficticia-a";
    private const string ContaB = "conta-ficticia-b";

    [Fact(DisplayName = "Os assinantes gravados voltam na leitura do processo, na ordem enviada, e devolvê-los mantém a lista")]
    public async Task AssinantesGravados_VoltamNaOrdemEFicamAoSeremDevolvidos()
    {
        (Guid processo, Guid tipoDaFase) = await ProcessoComUmaFaseAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAsDuasContas();
        using HttpClient cliente = host.CreateClient();

        using HttpResponseMessage gravada = await GravarAsync(cliente, processo, tipoDaFase, [ContaB, ContaA]);
        string[] lidos = await AssinantesLidosAsync(cliente, processo);
        using HttpResponseMessage regravada = await GravarAsync(cliente, processo, tipoDaFase, lidos);

        gravada.StatusCode.Should().Be(HttpStatusCode.NoContent, await gravada.Content.ReadAsStringAsync());
        regravada.StatusCode.Should().Be(HttpStatusCode.NoContent, await regravada.Content.ReadAsStringAsync());
        lidos.Should().Equal(ContaB, ContaA);
        (await AssinantesLidosAsync(cliente, processo)).Should().Equal(ContaB, ContaA);
    }

    [Fact(DisplayName = "Gravar o cronograma sem a lista retira os assinantes da fase, e a leitura devolve lista vazia")]
    public async Task GravarSemALista_RetiraOsAssinantes()
    {
        (Guid processo, Guid tipoDaFase) = await ProcessoComUmaFaseAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAsDuasContas();
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage comLista = await GravarAsync(cliente, processo, tipoDaFase, [ContaA]);
        comLista.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage semLista = await GravarAsync(cliente, processo, tipoDaFase, null);

        semLista.StatusCode.Should().Be(HttpStatusCode.NoContent, await semLista.Content.ReadAsStringAsync());
        (await AssinantesLidosAsync(cliente, processo)).Should().BeEmpty();
    }

    [Theory(DisplayName = "Gravar o cronograma com a lista nula ou vazia retira os assinantes da fase")]
    [InlineData(null)]
    [InlineData("[]")]
    public async Task GravarComListaNulaOuVazia_RetiraOsAssinantes(string? lista)
    {
        (Guid processo, Guid tipoDaFase) = await ProcessoComUmaFaseAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAsDuasContas();
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage comLista = await GravarAsync(cliente, processo, tipoDaFase, [ContaA]);
        comLista.StatusCode.Should().Be(HttpStatusCode.NoContent);
        JsonObject fase = Fase(tipoDaFase, ordem: 1, mes: 1);
        fase["assinantes"] = lista is null ? null : JsonNode.Parse(lista);

        using HttpResponseMessage retirada = await EnviarCronogramaComCorpoCruAsync(cliente, processo, Corpo(fase));

        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
        (await AssinantesLidosAsync(cliente, processo)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A pessoa fora do cadastro recusa a gravação (422) na posição dela, sem repetir o código enviado, e a lista anterior continua")]
    public async Task PessoaForaDoCadastro_RecusaNaPosicaoEMantemALista()
    {
        (Guid processo, Guid tipoDaFase) = await ProcessoComUmaFaseAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAsDuasContas();
        using HttpClient cliente = host.CreateClient();
        using HttpResponseMessage inicial = await GravarAsync(cliente, processo, tipoDaFase, [ContaA]);
        inicial.StatusCode.Should().Be(HttpStatusCode.NoContent);

        using HttpResponseMessage recusada = await GravarAsync(cliente, processo, tipoDaFase, [ContaA, "conta-desconhecida"]);

        string corpo = await recusada.Content.ReadAsStringAsync();
        ErroDaRecusa erro = (await ErrosDaRecusaAsync(recusada)).Should().ContainSingle().Which;
        (erro.Campo, erro.Codigo).Should().Be(("fases[0].assinantes[1]", "uniplus.selecao.assinantes.nao_cadastrado"));
        corpo.Should().NotContain("conta-desconhecida");
        (await AssinantesLidosAsync(cliente, processo)).Should().Equal(ContaA);
    }

    private async Task<(Guid Processo, Guid TipoDaFase)> ProcessoComUmaFaseAsync() =>
        (await SemearProcessoEmRascunhoAsync(fixture.Factory, "PS assinantes no cronograma", OrigemCandidatos.ImportacaoExterna),
            await ObterTipoFaseSemeadaAsync(fixture.Factory, "ENSALAMENTO"));

    private static Task<HttpResponseMessage> GravarAsync(HttpClient cliente, Guid processo, Guid tipoDaFase, IReadOnlyList<string>? assinantes)
    {
        JsonObject fase = Fase(tipoDaFase, ordem: 1, mes: 1);
        if (assinantes is not null)
        {
            fase["assinantes"] = new JsonArray([.. assinantes.Select(static codigo => (JsonNode?)JsonValue.Create(codigo))]);
        }

        return EnviarCronogramaComCorpoCruAsync(cliente, processo, Corpo(fase));
    }

    private static async Task<string[]> AssinantesLidosAsync(HttpClient cliente, Guid processo) =>
        [.. (await LerProcessoComoJsonAsync(cliente, processo))["cronogramaFases"]![0]!["assinantes"]!.AsArray().Select(static codigo => codigo!.GetValue<string>())];

    private WebApplicationFactory<HostAssemblyMarker> HostComAsDuasContas()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>()).Returns(chamada =>
            (IReadOnlyList<AssinanteView>)[.. chamada.Arg<IReadOnlyCollection<string>>().Where(codigo => codigo is ContaA or ContaB)
                .Select(codigo => new AssinanteView(codigo, "Pessoa fictícia", UnidadesDeTeste.Ceps.OrigemId, true, true))]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes))));
    }
}
