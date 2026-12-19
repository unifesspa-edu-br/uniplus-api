namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ApuracaoDaHomologacao;

using System.Diagnostics;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using Xunit.Abstractions;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class VolumeDaConsultaComPostgresTests(CascadingFixture fixture, ITestOutputHelper saida)
{
    [Fact]
    public async Task Consultar_CincoMilInscricoes_InformaTotalEQuantidadeDeComandos()
    {
        await using CenarioDaConsultaComPostgres cenario = await CenarioDaConsultaComPostgres.CriarAsync(fixture);
        await cenario.InscreverAsync(5000);
        using ContadorDeComandosDaConsulta contador = new(cenario.Banco.ContextId.InstanceId);
        Stopwatch tempo = Stopwatch.StartNew();
        ResultadoDaApuracaoPaginada<ApuracaoDaInscricaoDto> pagina = await cenario.ConsultarAsync();
        tempo.Stop();
        pagina.Total.Should().Be(5000);
        pagina.Itens.Should().HaveCount(3);
        contador.Quantidade.Should().BeInRange(1, 250);
        saida.WriteLine("Consulta: {0} comandos SQL em {1} ms.", contador.Quantidade, tempo.ElapsedMilliseconds);
    }
}
