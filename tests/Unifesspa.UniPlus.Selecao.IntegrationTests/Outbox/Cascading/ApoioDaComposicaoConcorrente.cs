namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Testes.Compartilhado;

internal static class ApoioDaComposicaoConcorrente
{
    internal const string CodigoNaRespostaDaBancaComDesignacao = "uniplus.selecao.retificacao.banca_com_designacao_nao_sai";

    internal static void ConfigurarOHost(IWebHostBuilder construtor, IInterceptor interceptador)
    {
        construtor.ConfigureAppConfiguration((_, configuracao) => configuracao.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["TravaDoProcesso:EsperaMaxima"] = TimeSpan.FromSeconds(30).ToString("c", CultureInfo.InvariantCulture),
        }));
        construtor.ConfigureTestServices(servicos => servicos.ConfigureDbContext<MonolitoDbContext>(opcoes => opcoes.AddInterceptors(interceptador)));
    }

    private static async Task ConcederDesignacaoAsync(IServiceProvider servicos, string conta)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(servicos, PermissaoSelecao.BancasDesignar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(servicos, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
    }
    internal static async Task<string> CriarContaComDesignacaoAsync(IServiceProvider servicos)
    {
        string conta = Guid.NewGuid().ToString();
        await ConcederDesignacaoAsync(servicos, conta);
        return conta;
    }

    internal static async Task<HttpResponseMessage> EnviarAsync(HttpClient cliente, string conta, string rota, object corpo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(rota, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(corpo);
        return await cliente.SendAsync(pedido);
    }

    internal static async Task ConferirRecusaAsync(HttpResponseMessage resposta, string codigo)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonNode.Parse(corpo)!["errors"]!.AsArray().Select(erro => erro!["code"]!.GetValue<string>()).Should().Contain(codigo);
    }


}

internal sealed class HostDaComposicaoConcorrente : IAsyncDisposable
{
    private readonly WebApplicationFactory<HostAssemblyMarker> _host;
    internal HttpClient Cliente { get; }

    internal HostDaComposicaoConcorrente(CascadingFixture fixture, IInterceptor interceptador)
    {
        _host = fixture.Factory.WithWebHostBuilder(construtor => ApoioDaComposicaoConcorrente.ConfigurarOHost(construtor, interceptador));
        Cliente = _host.CreateClient();
    }

    public async ValueTask DisposeAsync()
    {
        Cliente.Dispose();
        await _host.DisposeAsync();
    }
}
