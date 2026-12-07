namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class DependenciasDoResumoDeGrupoEndpointTests(ConfiguracaoEndpointFixture fixture)
    : DadoCandidatoAdminEndpointTestBase(fixture)
{
    [Fact]
    public async Task ObterPorCodigo_ResumoDeGrupo_DevolveCampoResumido()
    {
        using HttpClient client = Fixture.Factory.CreateClient();
        string membro = CodigoUnico();
        string resumo = CodigoUnico();
        await CadastrarAsync(client, DadoBooleanoDeMembro(membro));
        await CadastrarAsync(client, Agregado(membro, resumo), "/agregados");
        using HttpResponseMessage response = await client.GetAsync(new Uri($"/api/configuracao/dados-candidato/{resumo}", UriKind.Relative));
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement corpo = await response.Content.ReadFromJsonAsync<JsonElement>();
        corpo.GetProperty("dado").GetProperty("dependencias").EnumerateArray()
            .Select(static item => item.GetString()).Should().Equal(membro);
    }
}
