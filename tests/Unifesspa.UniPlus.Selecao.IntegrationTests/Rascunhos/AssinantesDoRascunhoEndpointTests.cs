namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AssinantesDoRascunhoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Dois assinantes desconhecidos retornam 422 com duas posições sem criar rascunho")]
    public async Task Criar_DoisAssinantesDesconhecidos_RecusaSemGravar()
    {
        const string conta = "conta-ficticia-teste";
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCadastros();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(conta, UnidadesDeTeste.Ceps.OrigemId);
        int antes = await ContarAsync();
        using HttpResponseMessage resposta = await cliente.EnviarAsync(conta, HttpMethod.Post, ClienteDoRascunhoDeTeste.Rota,
            """{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"identificacao":{"nome":"Processo fictício","unidadeAdministradoraCodigo":"CEPS"},"cronograma":{"fases":[{"chave":"inscricao","tipoFaseCodigo":"INSCRICAO","assinantes":["conta-ficticia-a","conta-ficticia-b"]}]}}""", chave: Guid.CreateVersion7().ToString());
        await ConferirRecusaAsync(resposta);
        (await ContarAsync()).Should().Be(antes);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComCadastros()
    {
        ITipoFaseReader tipos = Substitute.For<ITipoFaseReader>();
        tipos.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(tipos));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
        }));
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableContent);
        JsonElement corpo = await ClienteDoRascunhoDeTeste.Corpo(resposta);
        corpo.GetProperty("errors").EnumerateArray().Select(static erro => erro.GetProperty("field").GetString()).Should().Equal(
            "/cronograma/fases/0/assinantes/0", "/cronograma/fases/0/assinantes/1");
        corpo.ToString().Should().NotContain("conta-ficticia");
    }

    private async Task<int> ContarAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().RascunhosDeProcessosSeletivos.IgnoreQueryFilters().CountAsync();
    }
}
