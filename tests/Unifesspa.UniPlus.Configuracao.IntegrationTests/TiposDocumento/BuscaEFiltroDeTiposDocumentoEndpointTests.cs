namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposDocumento;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class BuscaEFiltroDeTiposDocumentoEndpointTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Rota = "/api/configuracao/tipos-documento";

    [Fact]
    public async Task Listar_BuscaPorNomeEncontraAlemDaPrimeiraPagina_IgnoraCaixaEAcento()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        await cenario.CriarAsync("Primeiro documento");
        await cenario.CriarAsync("Segundo documento");
        Guid esperado = await cenario.CriarAsync($"Declaração {cenario.Codigo}");
        using HttpClient cliente = cenario.Cliente();
        Guid[] ids = await ConsultarAsync(cliente, $"q=declaracao%20{cenario.Codigo.ToLowerInvariant()}&limit=1");
        ids.Should().Equal(esperado);
    }

    [Fact]
    public async Task Listar_BuscaPorCodigo_TrataSublinhadoComoTexto()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        Guid esperado = await cenario.CriarAsync("Nome sem o código", codigo: cenario.Codigo);
        await cenario.CriarAsync("Outro nome", codigo: cenario.Codigo.Replace("_", "A", StringComparison.Ordinal));
        using HttpClient cliente = cenario.Cliente();
        (await ConsultarAsync(cliente, $"q={cenario.Codigo}")).Should().Equal(esperado);
    }

    [Fact]
    public async Task Listar_CategoriaNaoCadastrada_RetornaTiposQueAGravaram()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        Guid anterior = await cenario.CriarAsync("A primeiro", "OUTRA_CATEGORIA", $"{cenario.Codigo}_A");
        Guid esperado = await cenario.CriarAsync("Z tipo de teste", codigo: $"{cenario.Codigo}_Z");
        anterior.CompareTo(esperado).Should().BeLessThan(0);
        using HttpClient cliente = cenario.Cliente();
        (await ConsultarAsync(cliente, $"categoria={cenario.Categoria}&limit=1")).Should().Equal(esperado);
    }

    [Fact]
    public async Task Listar_BuscaECategoria_CombinamOsFiltros()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        Guid esperado = await cenario.CriarAsync($"Nome {cenario.Codigo}");
        await cenario.CriarAsync($"Nome {cenario.Codigo}", "OUTRA_CATEGORIA");
        using HttpClient cliente = cenario.Cliente();
        (await ConsultarAsync(cliente, $"q={cenario.Codigo}&categoria={cenario.Categoria}")).Should().Equal(esperado);
    }

    [Fact]
    public async Task Listar_SemResultado_RetornaListaVazia()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        using HttpClient cliente = cenario.Cliente();
        (await ConsultarAsync(cliente, $"q={cenario.Codigo}")).Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_BuscaLonga_RecusaSemRepetirTexto()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        using HttpClient cliente = cenario.Cliente();
        string busca = new('x', 201);
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri($"{Rota}?q={busca}", UriKind.Relative));
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        corpo.Should().Contain("uniplus.consulta.busca_muito_longa").And.NotContain(busca);
    }

    [Fact]
    public async Task Listar_BuscaLongaECategoriaMalformada_AcumulaRecusasEmOrdem()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        using HttpClient cliente = cenario.Cliente();
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri($"{Rota}?q={new string('x', 201)}&categoria=invalida", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("errors").EnumerateArray().Select(e => (e.GetProperty("field").GetString(), e.GetProperty("code").GetString()))
            .Should().Equal(("q", "uniplus.consulta.busca_muito_longa"), ("categoria", "uniplus.configuracao.tipo_documento.categoria_formato_invalido"));
    }

    private static async Task<Guid[]> ConsultarAsync(HttpClient cliente, string consulta)
    {
        using HttpResponseMessage resposta = await cliente.GetAsync(new Uri($"{Rota}?{consulta}", UriKind.Relative));
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return [.. await TiposConceitoHttpDeTeste.IdsDaPaginaAsync(resposta)];
    }
}
