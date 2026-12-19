namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services.ConsultaDaApuracao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class RecusaIndividualDaConsultaTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_VersaoDeFormularioAusente_RecusaSomenteInscricaoAfetada()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDasAlternativas.CriarAsync(fixture, comEnquadramento: true);
        Guid[] ids = await InscricoesComVersaoAusenteAsync(cenario);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync();
        pagina.Itens.Single(i => i.InscricaoId == ids[0]).ApuracaoRecusada.Should().BeNull();
        pagina.Itens.Single(i => i.InscricaoId == ids[1]).ApuracaoRecusada!.Codigo.Should().Be("ENQUADRAMENTO_INDISPONIVEL");
    }

    [Fact]
    public async Task Consultar_FiltroSemSugestao_RetornaInscricaoComEnquadramentoIndisponivel()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDasAlternativas.CriarAsync(fixture, comEnquadramento: true);
        Guid[] ids = await InscricoesComVersaoAusenteAsync(cenario);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync(cenario.Pedido(sugestao: SugestaoNaApuracao.SemSugestao));
        pagina.Total.Should().Be(1);
        pagina.Itens.Should().ContainSingle().Which.InscricaoId.Should().Be(ids[1]);
    }

    private static async Task<Guid[]> InscricoesComVersaoAusenteAsync(CenarioDaConsultaComPostgres cenario)
    {
        Guid[] ids = await cenario.InscreverAsync(2);
        Guid versaoAusente = Guid.NewGuid();
        await cenario.Banco.Inscricoes.Where(i => i.Id == ids[1]).ExecuteUpdateAsync(
            atualizacao => atualizacao.SetProperty(i => i.VersaoFormularioId, versaoAusente));
        cenario.Banco.ChangeTracker.Clear();
        return ids;
    }
}
