namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EvidenciaDaConsultaComPostgresTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_InscricoesAbertas_InformaPeriodoAindaAberto()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture, DateTimeOffset.UtcNow.AddDays(1));
        await cenario.InscreverAsync(1);
        ApuracaoDaInscricaoDto inscricao = (await cenario.ConsultarAsync()).Itens.Should().ContainSingle().Which;
        inscricao.Alternativas!.Single().Condicoes.Single().Evidencia.Forma.Codigo.Should().Be("INSCRICOES_AINDA_ABERTAS");
    }

    [Fact]
    public async Task Consultar_SemEnvioAoInep_InformaConsultaAindaNaoGerada()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(1);
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> resultado = await cenario.ConsultarAsync();
        ApuracaoDaInscricaoDto inscricao = resultado.Itens.Should().ContainSingle().Which;
        AlternativaDaApuracaoDto alternativa = inscricao.Alternativas.Should().ContainSingle().Which;
        CondicaoDaApuracaoDto condicao = alternativa.Condicoes.Should().ContainSingle().Which;
        alternativa.Posicao.Should().Be(1);
        condicao.Posicao.Should().Be(1);
        condicao.EdicaoDoExame.Should().Be(2025);
        condicao.Evidencia.Forma.Codigo.Should().Be("CONSULTA_AINDA_NAO_GERADA");
        condicao.Situacao.Codigo.Should().Be("EM_APURACAO");
        inscricao.Sugestao!.Codigo.Should().Be("NAO_DEFERIR");
    }
}
