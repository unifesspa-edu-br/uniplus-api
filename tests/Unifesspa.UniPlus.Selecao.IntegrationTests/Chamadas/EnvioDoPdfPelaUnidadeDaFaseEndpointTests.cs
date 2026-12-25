namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Chamadas;

using System.Net;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static CenarioDaPublicacaoDeChamada;

/// <summary>
/// A unidade que conduz a fase publica a chamada do começo ao fim, inclusive o envio do PDF do ato, sem depender de
/// permissão na unidade dona do processo.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class EnvioDoPdfPelaUnidadeDaFaseEndpointTests(CascadingFixture fixture, MinioContainerFixture minio)
    : IClassFixture<MinioContainerFixture>
{
    [Fact(DisplayName = "Quem só tem permissão na unidade da fase envia o PDF do ato e publica a chamada com ele")]
    public async Task EnviarEPublicar_PermissaoSoNaUnidadeDaFase_201()
    {
        EnvioPelaUnidadeDaFaseDeTeste envio = new(fixture, minio, "uniplus-ato-da-chamada");
        await envio.PrepararAsync();
        await using CenarioDaPublicacaoDeChamada cenario = await CriarComResultadoAsync(fixture, "envio pela unidade da fase");
        (await UnidadeDonaAsync(cenario)).Should().NotBeNull().And.NotBe(cenario.UnidadeDaFaseId);

        Guid documento = await envio.EnviarAsync(
            ContaComPermissao, EnvioPelaUnidadeDaFaseDeTeste.Rota(cenario.Publicado.ProcessoId, cenario.FaseId));
        using HttpResponseMessage publicada = await cenario.PublicarAsync(
            cenario.Pedido(1, await cenario.ResumoAsync(), ConvocacaoDoCenario.Ato(documento)));

        publicada.StatusCode.Should().Be(HttpStatusCode.Created, await publicada.Content.ReadAsStringAsync());
        (await cenario.Convocacao.PublicadasAsync()).Should().ContainSingle()
            .Which.DocumentoPrincipalId.Should().Be(documento);
    }

    private static async Task<Guid?> UnidadeDonaAsync(CenarioDaPublicacaoDeChamada cenario)
    {
        await using AsyncServiceScope escopo = cenario.Servicos.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<IUnidadeDonaDoProcesso>().DoProcessoAsync(cenario.Publicado.ProcessoId);
    }
}
