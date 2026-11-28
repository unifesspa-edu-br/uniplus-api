namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A prorrogação aceita pelo envio único: o prazo novo fica gravado no processo e na versão, o período do edital e o ato
/// acompanham, e repetir o envio com a mesma chave e o mesmo corpo devolve o mesmo ETag sem criar outra versão.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ProrrogacaoPeloEnvioUnicoEndpointTests
{
    private const int DiasDeProrrogacao = 10;

    private readonly CascadingFixture _fixture;

    public ProrrogacaoPeloEnvioUnicoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A prorrogação aceita grava o prazo novo no processo, na versão, no período do edital e no ato, e o envio repetido devolve o mesmo ETag com uma só versão nova")]
    public async Task ProrrogacaoAceita_GravaOPrazoNovoEORepeticaoDevolveOMesmoETag()
    {
        (HttpClient client, Guid processoId, Guid documento) = await PublicadoAsync(_fixture, nameof(ProrrogacaoAceita_GravaOPrazoNovoEORepeticaoDevolveOMesmoETag));
        (JsonObject configuracao, string etag, DateTimeOffset fimAntes, DateTimeOffset fimNovo) = await ComOFimDaPrimeiraFaseMudadoAsync(client, processoId, DiasDeProrrogacao);
        JsonObject corpo = CorpoDa(documento);
        corpo["configuracao"] = configuracao;
        string chave = Guid.CreateVersion7().ToString("N");

        (HttpStatusCode primeira, string? etagDaPrimeira, string corpoDaPrimeira) = await EnviarAsync(client, processoId, corpo, etag, chave);
        (HttpStatusCode repeticao, string? etagDaRepeticao, _) = await EnviarAsync(client, processoId, corpo, etag, chave);

        primeira.Should().Be(HttpStatusCode.NoContent, corpoDaPrimeira);
        repeticao.Should().Be(HttpStatusCode.NoContent);
        etagDaPrimeira.Should().NotBeNullOrEmpty();
        etagDaRepeticao.Should().Be(etagDaPrimeira, "a repetição devolve a resposta guardada da chave");
        await ConferirOPrazoNovoGravadoAsync(processoId, fimAntes, fimNovo);
    }

    private async Task ConferirOPrazoNovoGravadoAsync(Guid processoId, DateTimeOffset fimAntes, DateTimeOffset fimNovo)
    {
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(_fixture, processoId);
        versoes.Should().HaveCount(2, "a repetição com a mesma chave não cria outra versão");
        VersaoConfiguracao anterior = versoes[0];
        VersaoConfiguracao nova = versoes[1];
        FimDaPrimeiraFaseNaVersao(anterior).Should().Be(fimAntes);
        FimDaPrimeiraFaseNaVersao(nova).Should().Be(fimNovo, "o prazo novo fica gravado na versão");
        FimDoPeriodoDoEdital(nova).Should().Be(fimNovo, "o período do edital acompanha a fase que o ancora");
        nova.AtoCriadorRetificaId.Should().Be(anterior.AtoCriadorId, "o ato novo emenda o ato da versão anterior");
        nova.AtoCriadorHash.Should().NotBe(anterior.AtoCriadorHash, "o ato novo carrega o período novo do edital");
        (await FimDaPrimeiraFaseNoProcessoAsync(processoId)).Should().Be(fimNovo, "o prazo novo fica gravado no processo");
    }

    private static async Task<(HttpStatusCode Status, string? ETag, string Corpo)> EnviarAsync(
        HttpClient client, Guid processoId, JsonObject corpo, string etag, string chave)
    {
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processoId, corpo, etag, chave);
        using HttpResponseMessage resposta = await client.SendAsync(pedido);

        return (resposta.StatusCode, resposta.Headers.ETag?.Tag, await resposta.Content.ReadAsStringAsync());
    }

    private static DateTimeOffset FimDaPrimeiraFaseNaVersao(VersaoConfiguracao versao) =>
        Instante(JsonNode.Parse(versao.ConfiguracaoCongelada)!["cronogramaFases"]!["fases"]![0]!["fim"]);

    private static DateTimeOffset FimDoPeriodoDoEdital(VersaoConfiguracao versao) =>
        Instante(JsonNode.Parse(versao.ConfiguracaoCongelada)!["periodo"]!["fim"]);

    private static DateTimeOffset Instante(JsonNode? texto) =>
        DateTimeOffset.Parse(texto!.GetValue<string>(), CultureInfo.InvariantCulture);

    private async Task<DateTimeOffset> FimDaPrimeiraFaseNoProcessoAsync(Guid processoId)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        ProcessoSeletivo processo = await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().ProcessosSeletivos
            .AsNoTracking().Include(p => p.CronogramaFases).SingleAsync(p => p.Id == processoId);

        return processo.CronogramaFases.Single().Fim!.Value;
    }
}
