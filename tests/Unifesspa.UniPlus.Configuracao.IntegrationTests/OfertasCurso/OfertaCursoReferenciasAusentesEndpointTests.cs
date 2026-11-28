namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.OfertasCurso.ApoioDosEndpointsDeOfertaCurso;

/// <summary>
/// O curso, o local e a unidade ofertante omitidos ou nulos na criação da oferta são recusados com 422 e o código genérico
/// de obrigatório, todos juntos e com as demais recusas; o informado que não existe segue recusado como inexistente, e nada
/// é gravado.
/// </summary>
[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class OfertaCursoReferenciasAusentesEndpointTests
{
    private readonly ConfiguracaoEndpointFixture _fixture;
    private readonly ApoioDosEndpointsDeOfertaCurso _apoio;

    public OfertaCursoReferenciasAusentesEndpointTests(ConfiguracaoEndpointFixture fixture)
    {
        _fixture = fixture;
        _apoio = new ApoioDosEndpointsDeOfertaCurso(fixture);
    }

    [Theory(DisplayName = "POST sem o curso, o local ou a unidade, omitido ou nulo, retorna 422 apontando o campo")]
    [InlineData("cursoId", true)]
    [InlineData("cursoId", false)]
    [InlineData("localOfertaId", true)]
    [InlineData("localOfertaId", false)]
    [InlineData("unidadeOfertanteOrigemId", true)]
    [InlineData("unidadeOfertanteOrigemId", false)]
    public async Task Criar_ReferenciaAusente_Retorna422(string campo, bool omitido)
    {
        DependenciasDaOferta dependencias = await _apoio.SemearDependenciasAsync("oferta-ausente");
        Dictionary<string, object?> corpo = CorpoOferta(dependencias);
        AusentarCampo(corpo, campo, omitido);

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarPostAdmin(client, corpo);

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, campo);
        (await _apoio.OfertasGravadasAsync(dependencias.CursoId, dependencias.LocalOfertaId)).Should().BeEmpty();
    }

    private static void AusentarCampo(Dictionary<string, object?> corpo, string campo, bool omitido)
    {
        if (omitido)
        {
            corpo.Remove(campo);
        }
        else
        {
            corpo[campo] = null;
        }
    }

    [Fact(DisplayName = "POST sem curso, local, unidade e código devolve as quatro recusas na mesma resposta")]
    public async Task Criar_QuatroCamposAusentes_RecusaOsQuatroJuntos()
    {
        Dictionary<string, object?> corpo = CorpoOferta(new DependenciasDaOferta(Guid.Empty, Guid.Empty, Guid.Empty));
        corpo.Remove("cursoId");
        corpo.Remove("localOfertaId");
        corpo.Remove("unidadeOfertanteOrigemId");
        corpo.Remove("codigo");

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarPostAdmin(client, corpo);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().Equal("cursoId", "localOfertaId", "unidadeOfertanteOrigemId", "codigo");
    }

    [Fact(DisplayName = "POST sem o curso e com programa inválido devolve as duas recusas na mesma resposta")]
    public async Task Criar_CursoAusenteEProgramaInvalido_AcumulaAsDuas()
    {
        DependenciasDaOferta dependencias = await _apoio.SemearDependenciasAsync("oferta-ausente-programa");
        Dictionary<string, object?> corpo = CorpoOfertaCom(dependencias, ("cursoId", null), ("programaDeOferta", "PROUNI"));

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarPostAdmin(client, corpo);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().Equal("cursoId", "programaDeOferta");
    }

    [Fact(DisplayName = "POST com curso, local e unidade informados que não existem devolve as três recusas de inexistente juntas")]
    public async Task Criar_TresReferenciasInexistentes_RecusaAsTresJuntas()
    {
        Dictionary<string, object?> corpo = CorpoOferta(new DependenciasDaOferta(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await EnviarPostAdmin(client, corpo);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("errors").EnumerateArray().Select(static e => e.GetProperty("field").GetString())
            .Should().Equal("cursoId", "localOfertaId", "unidadeOfertanteOrigemId");
    }
}
