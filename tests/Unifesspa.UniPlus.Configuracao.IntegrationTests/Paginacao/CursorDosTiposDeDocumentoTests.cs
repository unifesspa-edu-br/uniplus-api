namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Paginacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.TiposDocumento;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;

[Collection(ConfiguracaoEndpointCollection.Name)]
public sealed class CursorDosTiposDeDocumentoTests(ConfiguracaoEndpointFixture fixture)
{
    private const string Rota = "/api/configuracao/tipos-documento";

    [Fact]
    public async Task Continuar_BuscaTrocada_Recusa()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        await CriarTiposAsync(cenario);
        using ProvaDoCursor prova = Prova(cenario);
        await prova.RecusaTrocaAsync(Consulta(cenario), "q", "outra busca");
    }

    [Fact]
    public async Task Continuar_CategoriaTrocada_Recusa()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        await CriarTiposAsync(cenario);
        using ProvaDoCursor prova = Prova(cenario);
        await prova.RecusaTrocaAsync(Consulta(cenario), "categoria", "OUTRA_CATEGORIA");
    }

    [Fact]
    public async Task Continuar_BuscaECategoria_RepeteFiltrosEPercorreSemRepeticao()
    {
        await using CenarioDeBuscaDeTiposDocumento cenario = new(fixture);
        Guid[] esperados = await CriarTiposAsync(cenario);
        using ProvaDoCursor prova = Prova(cenario);
        string proximo = await prova.ProximoAsync(Consulta(cenario));
        string anterior = await prova.AnteriorDaSegundaAsync(Consulta(cenario));
        ConferirFiltros(proximo, cenario);
        ConferirFiltros(anterior, cenario);
        using ConsultaPaginada consulta = new(cenario.Cliente(), Rota);
        (await consulta.PercorrerAsync(Consulta(cenario), 1)).Should().Equal(esperados.Order());
        await prova.ConfereOLinkAnteriorAsync(Consulta(cenario), link => LinkDePaginacao.ComParametro(link, "categoria", "OUTRA_CATEGORIA"));
    }

    private static async Task<Guid[]> CriarTiposAsync(CenarioDeBuscaDeTiposDocumento cenario) =>
        [await cenario.CriarAsync($"Nome {cenario.Codigo} A"), await cenario.CriarAsync($"Nome {cenario.Codigo} B"), await cenario.CriarAsync($"Nome {cenario.Codigo} C")];

    private ProvaDoCursor Prova(CenarioDeBuscaDeTiposDocumento cenario) =>
        new(new ConsultaPaginada(cenario.Cliente(), Rota), new CursoresDeTeste(fixture.Factory.Services));

    private static string Consulta(CenarioDeBuscaDeTiposDocumento cenario) => $"q={cenario.Codigo}&categoria={cenario.Categoria}";

    private static void ConferirFiltros(string link, CenarioDeBuscaDeTiposDocumento cenario)
    {
        LinkDePaginacao.Valor(link, "q").Should().Be(cenario.Codigo);
        LinkDePaginacao.Valor(link, "categoria").Should().Be(cenario.Categoria);
    }
}
