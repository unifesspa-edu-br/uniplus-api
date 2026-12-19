namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class FiltrosDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(SugestaoPedida.Todas, 5)]
    [InlineData(SugestaoPedida.NaoDeferir, 5)]
    [InlineData(SugestaoPedida.Deferir, 0)]
    [InlineData(SugestaoPedida.SemSugestao, 0)]
    public async Task Consultar_SugestaoFiltrada_RetornaTotalCorrespondente(SugestaoPedida sugestao, int total)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(5);
        ConsultarApuracaoDaHomologacaoResult pagina = await cenario.ConsultarAsync(cenario.Pedido(sugestao: sugestao));
        pagina.Total.Should().Be(total);
        pagina.Itens.Should().HaveCount(Math.Min(total, 3));
    }

    [Fact]
    public async Task Consultar_NumeroSemPermissao_RecusaFiltro()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(1);
        Result<ConsultarApuracaoDaHomologacaoResult> resultado = await cenario.ConsultarResultadoAsync(
            cenario.Pedido(numero: $"UNI-{ids[0].ToString("N")[^16..]}"));
        resultado.IsFailure.Should().BeTrue();
        resultado.Errors.Should().Contain(erro => erro.Field == "numeroDaInscricao");
    }
}
