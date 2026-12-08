namespace Unifesspa.UniPlus.Host.IntegrationTests.Perfis;

using System.Net;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;

[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class RecusaComExpiracaoNoHostTests : AprovacaoDaVersaoNoHostTestBase, IDisposable
{
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;

    public RecusaComExpiracaoNoHostTests(MonolitoDaInstalacaoFixture fixture) : base(fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        _host = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio))));
    }

    [Fact(DisplayName = "Recusa comum confirma a expiração e é reproduzida pela chave")]
    public async Task RemocaoInvalida_ComPendenteVencida_GravaExpiracaoEReproduzRecusa()
    {
        await ResetarAsync();
        using HttpClient gestor = await GestorAsync();
        Envio vigente = await PerfilVigenteAsync(gestor, Consultar);
        Envio pendente = await CriarVersaoAsync(gestor, vigente.PerfilId, Nome(), Consultar);
        _relogio.Advance(TimeSpan.FromDays(90));
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await RemoverBrutoAsync(gestor, vigente.PerfilId, [Sensivel], chave: chave);
        await ConferirRecusaDoPerfilAsync(primeira, HttpStatusCode.UnprocessableEntity, "remocao_invalida");
        (await SituacaoDaVersaoNoBancoAsync(pendente.VersaoId)).Should().Be("EXPIRADA");
        await AtomicidadeHttp.ConferirReplayAsync(
            () => RemoverBrutoAsync(gestor, vigente.PerfilId, [Sensivel], chave: chave), primeira, primeira.StatusCode);
    }

    private protected override HttpClient NovoCliente() => _host.CreateClient();

    public void Dispose()
    {
        _host.Dispose();
        GC.SuppressFinalize(this);
    }
}
