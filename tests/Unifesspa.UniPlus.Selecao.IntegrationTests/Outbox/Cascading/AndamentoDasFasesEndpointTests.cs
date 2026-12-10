namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

[Collection(CascadingCollection.Name)]
public sealed class AndamentoDasFasesEndpointTests(CascadingFixture fixture)
{
    private static readonly DateTimeOffset Instante = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Consultar_SemAutenticacao_RecusaAConsulta()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await client.GetAsync($"/api/selecao/processos-seletivos/{Guid.CreateVersion7()}/andamento-fases");
        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Consultar_ComApenasPermissaoDeAcompanhar_RespondeComoProcessoInexistente()
    {
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComInscricaoAsync(
            fixture, nameof(Consultar_ComApenasPermissaoDeAcompanhar_RespondeComoProcessoInexistente), Instante, Instante.AddDays(10));
        const string conta = "diogo.souza";
        await CicloNovoDoResultadoPreliminarEndpointTests.ConcederSoAConsultaAsync(cenario.Servicos, cenario.ProcessoId, conta);
        using HttpResponseMessage existente = await ConsultaDoAndamentoDeTeste.ConsultarComoAsync(cenario.Cliente, cenario.ProcessoId, conta);
        using HttpResponseMessage inexistente = await ConsultaDoAndamentoDeTeste.ConsultarComoAsync(cenario.Cliente, Guid.CreateVersion7(), conta);
        existente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(existente.StatusCode);
        (await existente.Content.ReadAsStringAsync()).Should().NotContain("andamento");
    }
}
