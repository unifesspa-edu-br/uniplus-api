namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AcessoPelaDesignacaoDaConsultaTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_SemDesignacao_RetornaNaoEncontrado(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        string pessoa = await ConcederSemDesignacaoAsync(cenario);
        await ConferirRecusaAsync(cenario, pessoa, cenario.Ato.Vinculos.BancaId, sufixo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_DesignacaoEncerrada_RetornaNaoEncontrado(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        string pessoa = await ConcederSemDesignacaoAsync(cenario);
        DateTimeOffset agora = fixture.Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow();
        await DesignarAsync(cenario, pessoa, agora.AddDays(-2), agora.AddDays(-1));
        await ConferirRecusaAsync(cenario, pessoa, cenario.Ato.Vinculos.BancaId, sufixo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_DesignacaoAindaNaoIniciada_RetornaNaoEncontrado(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        string pessoa = await ConcederSemDesignacaoAsync(cenario);
        await DesignarAsync(cenario, pessoa, fixture.Factory.Services.GetRequiredService<TimeProvider>().GetUtcNow().AddDays(1), null);
        await ConferirRecusaAsync(cenario, pessoa, cenario.Ato.Vinculos.BancaId, sufixo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_BancaForaDaCompetencia_RetornaNaoEncontrado(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        await ConferirRecusaAsync(cenario, pessoa, Guid.NewGuid(), sufixo);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_TitularEmExercicio_RetornaInscricao(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        string pessoa = await AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, pessoa, cenario.Ato.Vinculos.BancaId, sufixo);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetArrayLength().Should().Be(1);
        documento.RootElement[0].GetProperty("numeroInscricao").GetString().Should().StartWith("UNI-");
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_SubstitutoEmExercicio_RetornaInscricao(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        (_, string substituto) = await SubstituicaoDaConsultaDeTeste.PrepararAsync(fixture, cenario);
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, substituto, cenario.Ato.Vinculos.BancaId, sufixo);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        using JsonDocument documento = JsonDocument.Parse(corpo);
        documento.RootElement.GetArrayLength().Should().Be(1);
        documento.RootElement[0].GetProperty("numeroInscricao").GetString().Should().StartWith("UNI-");
    }

    [Theory]
    [InlineData("")]
    [InlineData("/identificadores")]
    public async Task Consultar_TitularSubstituido_RetornaNaoEncontrado(string sufixo)
    {
        await using CenarioDaConsultaComPostgres cenario = await CriarCenarioAsync();
        (string titular, _) = await SubstituicaoDaConsultaDeTeste.PrepararAsync(fixture, cenario);
        await ConferirRecusaAsync(cenario, titular, cenario.Ato.Vinculos.BancaId, sufixo);
    }

    private async Task<CenarioDaConsultaComPostgres> CriarCenarioAsync()
    {
        CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(1);
        return cenario;
    }

    private Task<string> ConcederSemDesignacaoAsync(CenarioDaConsultaComPostgres cenario) =>
        AcessoDaConsultaDeTeste.ConcederAsync(fixture, cenario.Processo.ProcessoId, designar: false);

    private async Task DesignarAsync(CenarioDaConsultaComPostgres cenario, string pessoa, DateTimeOffset de, DateTimeOffset? ate) =>
        await ProcessoDoEnemPublicadoDeTeste.DesignarAsync(fixture, (cenario.Processo.ProcessoId, cenario.Ato),
            new PessoaDaBanca(TestAuthHandler.DefaultIssuer, pessoa), FuncaoNaBanca.Integrante, TitularidadeNaBanca.Titular, de, ate);

    private async Task ConferirRecusaAsync(CenarioDaConsultaComPostgres cenario, string pessoa, Guid banca, string sufixo)
    {
        using HttpResponseMessage resposta = await ConsultarAsync(cenario, pessoa, banca, sufixo);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContain("UNI-");
    }

    private async Task<HttpResponseMessage> ConsultarAsync(CenarioDaConsultaComPostgres cenario, string pessoa, Guid banca, string sufixo)
    {
        string rota = $"/api/selecao/processos-seletivos/{cenario.Processo.ProcessoId}/fases/{cenario.Ato.Fase.FaseId}/bancas/{banca}/apuracao-da-homologacao{sufixo}";
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = AcessoDaConsultaDeTeste.Pedido(rota, pessoa);
        return await cliente.SendAsync(pedido);
    }
}
