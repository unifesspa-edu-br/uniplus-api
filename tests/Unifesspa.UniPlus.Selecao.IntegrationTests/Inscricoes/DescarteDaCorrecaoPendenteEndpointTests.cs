namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class DescarteDaCorrecaoPendenteEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Descartar_SemCorrecao_RespondeNaoEncontrada()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = fixture.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.TrocarServicoDeTeste(
                ServiceDescriptor.Singleton<TimeProvider>(CenarioDeInscricaoPublicada.DentroDoPeriodo))));
        using HttpClient cliente = host.CreateClient();
        ProcessoSeletivo processo = ProcessoComFormulariosObrigatorios(nameof(Descartar_SemCorrecao_RespondeNaoEncontrada));
        await PublicarAsync(processo);
        await InscricaoPelaBordaDeTeste.IniciarAsync(cliente, processo.Id);
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Delete,
            $"/api/selecao/processos-seletivos/{processo.Id}/inscricao/correcao-pendente", "inscricao", null, null, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("uniplus.selecao.inscricao.correcao_pendente_nao_encontrada");
    }

    private async Task PublicarAsync(ProcessoSeletivo processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await PublicacaoDoProcessoDeTeste.PublicarEDivulgarAsync(db, processo, relogio: CenarioDeInscricaoPublicada.DentroDoPeriodo);
    }
}
