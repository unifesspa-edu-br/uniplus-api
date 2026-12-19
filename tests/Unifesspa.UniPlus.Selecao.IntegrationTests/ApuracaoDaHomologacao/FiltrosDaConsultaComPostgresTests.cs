namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class FiltrosDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(null, 5)]
    [InlineData(SugestaoNaApuracao.NaoDeferir, 5)]
    [InlineData(SugestaoNaApuracao.Deferir, 0)]
    [InlineData(SugestaoNaApuracao.SemSugestao, 0)]
    public async Task Consultar_SugestaoFiltrada_RetornaTotalCorrespondente(SugestaoNaApuracao? sugestao, int total)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(5);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync(cenario.Pedido(sugestao: sugestao));
        pagina.Total.Should().Be(total);
        pagina.Itens.Should().HaveCount(Math.Min(total, 3));
    }

}
