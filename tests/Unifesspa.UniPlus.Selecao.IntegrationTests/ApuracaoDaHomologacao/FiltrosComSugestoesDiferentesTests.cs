namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class FiltrosComSugestoesDiferentesTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(SugestaoPedida.Todas, 3)]
    [InlineData(SugestaoPedida.Deferir, 1)]
    [InlineData(SugestaoPedida.NaoDeferir, 2)]
    [InlineData(SugestaoPedida.SemSugestao, 0)]
    public async Task Consultar_ResultadosDistintos_FiltraSomenteSugestaoPedida(SugestaoPedida sugestao, int total)
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await SemearRetornoMistoAsync(cenario);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync(cenario.Pedido(sugestao: sugestao));
        pagina.Total.Should().Be(total);
        pagina.Itens.Select(item => item.InscricaoId).Should().BeEquivalentTo(Esperados(ids, sugestao));
    }

    private static async Task<Guid[]> SemearRetornoMistoAsync(CenarioDaConsultaComPostgres cenario)
    {
        Guid[] ids = await cenario.InscreverAsync(3);
        ApoioDoRetornoNaConsulta apoio = new(cenario);
        GeracaoDeEnvioAoInep envio = await apoio.EnviarAsync(ids);
        ResultadoDoCruzamento retorno = new([new InscritoComNota(ids[0], "240000000001", LotesDoEnemDeTeste.Areas())],
            [], [new ConflitoDeLinhas(ids[2], [2, 3])]);
        await apoio.ReceberAsync(envio, retorno);
        return ids;
    }

    private static Guid[] Esperados(Guid[] ids, SugestaoPedida sugestao) => sugestao switch
    {
        SugestaoPedida.Todas => ids,
        SugestaoPedida.Deferir => [ids[0]],
        SugestaoPedida.NaoDeferir => [ids[1], ids[2]],
        _ => []
    };
}
