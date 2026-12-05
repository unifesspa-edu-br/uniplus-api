namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TermosConsentimento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.TermosConsentimento.RequisicoesDeTermoConsentimento;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class ContratoDoPedidoDoTermoConsentimentoTests(ConfiguracaoEndpointFixture fixture)
{
    private const string ColecaoPath = "/api/configuracao/termos-consentimento";
    private const string AdminPath = "/api/configuracao/admin/termos-consentimento";
    [Fact(DisplayName = "POST e PUT aceitam o campo antigo e GET devolve o rascunho atualizado")]
    public async Task Rascunho_CampoAntigo_IgnoradoNaCriacaoEEdicao()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage criar = await EnviarAdmin(client, HttpMethod.Post, AdminPath,
            new { nome = $"Termo {Guid.NewGuid():N}", textoRascunho = "Inicial", baseLegalRascunho = "Base", formaAceiteRascunho = "antiga" });
        criar.StatusCode.Should().Be(HttpStatusCode.Created);
        Guid id = await criar.Content.ReadFromJsonAsync<Guid>();
        using HttpResponseMessage editar = await EnviarAdmin(client, HttpMethod.Put, $"{AdminPath}/{id}/rascunho",
            new { id, textoRascunho = "Atualizado", baseLegalRascunho = "Base", formaAceite = "antiga", formaAceiteRascunho = "antiga" });
        editar.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage obter = await client.GetAsync(new Uri($"{ColecaoPath}/{id}", UriKind.Relative));
        using JsonDocument json = JsonDocument.Parse(await obter.Content.ReadAsStringAsync());
        json.RootElement.GetProperty("textoRascunho").GetString().Should().Be("Atualizado");
        json.RootElement.TryGetProperty("formaAceiteRascunho", out _).Should().BeFalse();
    }

    [Fact(DisplayName = "A resposta do termo traz exatamente estas propriedades")]
    public async Task Obter_TermoExistente_DevolvePropriedadesDoContrato()
    {
        using HttpClient client = fixture.Factory.CreateClient();
        Guid id = await CriarTermo(client, CorpoValido());
        using HttpResponseMessage resposta = await client.GetAsync(new Uri($"{ColecaoPath}/{id}", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        using JsonDocument json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());

        json.RootElement.EnumerateObject().Select(static propriedade => propriedade.Name).Should().BeEquivalentTo(
            ["id", "codigo", "nome", "textoRascunho", "baseLegalRascunho", "revisado", "revisadoEm", "versoes", "criadoEm", "_links"]);
    }
}
