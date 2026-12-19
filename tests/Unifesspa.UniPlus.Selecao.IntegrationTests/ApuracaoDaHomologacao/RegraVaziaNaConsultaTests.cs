namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RegraVaziaNaConsultaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_RegraSemCondicoes_SugereDeferirSemParecer()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaRegraVazia.CriarAsync(fixture);
        await cenario.InscreverAsync(1);
        ApuracaoDaInscricaoDto inscricao = (await cenario.ConsultarAsync()).Itens.Should().ContainSingle().Which;
        inscricao.Sugestao!.Codigo.Should().Be("DEFERIR");
        inscricao.Alternativas.Should().BeEmpty();
        inscricao.ApuracaoRecusada.Should().BeNull();
    }
    [Theory]
    [InlineData(SugestaoPedida.Deferir, 1)]
    [InlineData(SugestaoPedida.NaoDeferir, 0)]
    [InlineData(SugestaoPedida.SemSugestao, 0)]
    public async Task Consultar_RegraSemCondicoes_FiltraPelaSugestao(SugestaoPedida sugestao, int total)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaRegraVazia.CriarAsync(fixture);
        await cenario.InscreverAsync(1);
        (await cenario.ConsultarAsync(cenario.Pedido(sugestao: sugestao))).Total.Should().Be(total);
    }
}

