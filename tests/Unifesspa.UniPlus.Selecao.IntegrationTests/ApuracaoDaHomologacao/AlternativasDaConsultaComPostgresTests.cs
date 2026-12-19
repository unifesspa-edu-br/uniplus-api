namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class AlternativasDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_DuasAlternativas_PreservaOrdemDasAlternativasECondicoes()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDasAlternativas.CriarAsync(fixture);
        await cenario.InscreverAsync(1);
        ApuracaoDaInscricaoDto item = (await cenario.ConsultarAsync()).Itens.Should().ContainSingle().Which;
        IReadOnlyList<AlternativaDaApuracaoDto> alternativas = item.Alternativas!;
        alternativas.Select(a => a.Posicao).Should().Equal(1, 2);
        alternativas[0].Condicoes.Select(c => c.Posicao).Should().Equal(1, 2);
        alternativas[0].Condicoes.Select(c => c.EdicaoDoExame).Should().Equal(2026, 2025);
        alternativas[1].Condicoes.Select(c => c.EdicaoDoExame).Should().Equal(2025);
    }
}
