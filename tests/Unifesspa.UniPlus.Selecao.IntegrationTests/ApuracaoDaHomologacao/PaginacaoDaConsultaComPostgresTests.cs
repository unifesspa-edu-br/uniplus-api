namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class PaginacaoDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_SeteInscricoes_PercorrePaginasEVoltaSemPerdas()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] ids = await cenario.InscreverAsync(7);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> primeira = await cenario.ConsultarAsync();
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> segunda = await ProximaAsync(cenario, primeira);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> terceira = await ProximaAsync(cenario, segunda);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> volta = await AnteriorAsync(cenario, terceira);
        primeira.Total.Should().Be(7);
        primeira.Itens.Concat(segunda.Itens).Concat(terceira.Itens).Select(i => i.InscricaoId).Should().Equal(ids.Order());
        volta.Itens.Select(i => i.InscricaoId).Should().Equal(segunda.Itens.Select(i => i.InscricaoId));
        terceira.Proximo.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_CursorDeOutroFiltro_RecusaConsulta()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(4);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> primeira = await cenario.ConsultarAsync();
        (string chave, Guid id) = primeira.Proximo!.Value;
        ConsultarApuracaoDaHomologacaoQuery pedido = cenario.Pedido(new(id, chave, 3, PaginationDirection.Next), SugestaoNaApuracao.SemSugestao);
        Func<Task> consultar = async () => await cenario.ConsultarAsync(pedido);
        await consultar.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    [Fact]
    public async Task Consultar_InclusaoAposPrimeiraPagina_NaoRepeteNemPerdeInscricoes()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        Guid[] iniciais = await cenario.InscreverAsync(4);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> primeira = await cenario.ConsultarAsync();
        Guid adicionada = await cenario.InscreverPosteriorAsync();
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> segunda = await ProximaAsync(cenario, primeira);
        primeira.Itens.Concat(segunda.Itens).Select(i => i.InscricaoId).Should().Equal(iniciais.Append(adicionada).Order());
        segunda.Total.Should().Be(5);
    }

    private static Task<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> ProximaAsync(
        CenarioDaConsultaComPostgres cenario, ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina)
    {
        (string chave, Guid id) = pagina.Proximo!.Value;
        return cenario.ConsultarAsync(cenario.Pedido(new(id, chave, 3, PaginationDirection.Next)));
    }

    private static Task<ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto>> AnteriorAsync(
        CenarioDaConsultaComPostgres cenario, ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina)
    {
        (string chave, Guid id) = pagina.Anterior!.Value;
        return cenario.ConsultarAsync(cenario.Pedido(new(id, chave, 3, PaginationDirection.Prev)));
    }
}
