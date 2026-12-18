namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class ServidorDeIdentidadeSemRespostaNoRascunhoEndpointTests(CascadingFixture fixture)
{
    private const string Conta = "conta-ficticia-teste";
    private const string Codigo = "uniplus.auth.servidor_de_identidade.indisponivel";
    private const string DocumentoComAssinantes =
        """{"formato":"uniplus.selecao.configuracao","versaoFormato":1,"identificacao":{"nome":"Processo fictício","unidadeAdministradoraCodigo":"CEPS"},"cronograma":{"fases":[{"chave":"inscricao","tipoFaseCodigo":"INSCRICAO","assinantes":["conta-ficticia-a"]}]}}""";

    [Fact(DisplayName = "Criar o rascunho com o servidor de identidade sem responder devolve 503 e não grava nada")]
    public async Task Criar_ServidorDeIdentidadeSemResponder_Recusa503SemGravar()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = HostSemServidorDeIdentidade();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        int antes = await ContarAsync();

        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            Conta, HttpMethod.Post, ClienteDoRascunhoDeTeste.Rota, DocumentoComAssinantes, chave: Guid.CreateVersion7().ToString());

        await ConferirIndisponibilidadeAsync(resposta);
        (await ContarAsync()).Should().Be(antes);
    }

    [Fact(DisplayName = "Substituir o documento com o servidor de identidade sem responder devolve 503 e mantém o documento salvo")]
    public async Task Substituir_ServidorDeIdentidadeSemResponder_Recusa503SemAlterar()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = HostSemServidorDeIdentidade();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await cliente.CriarAsync(Conta, "CEPS");
        string salvo = (await cliente.DocumentoGuardadoAsync(id)).ToJsonString();

        using HttpResponseMessage resposta = await cliente.EnviarAsync(
            Conta, HttpMethod.Put, $"{ClienteDoRascunhoDeTeste.Rota}/{id}", DocumentoComAssinantes, ifMatch: "\"1\"");

        await ConferirIndisponibilidadeAsync(resposta);
        (await cliente.DocumentoGuardadoAsync(id)).ToJsonString().Should().Be(salvo);
    }

    [Fact(DisplayName = "Com o servidor de identidade de volta, repetir o envio com a mesma chave confere os assinantes como antes")]
    public async Task Criar_ServidorDeIdentidadeDeVolta_ConfereOsAssinantes()
    {
        string chave = Guid.CreateVersion7().ToString();
        await using WebApplicationFactory<HostAssemblyMarker> fora = HostSemServidorDeIdentidade();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = fora };
        await cliente.ConcederAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage recusada = await cliente.EnviarAsync(Conta, HttpMethod.Post, ClienteDoRascunhoDeTeste.Rota, DocumentoComAssinantes, chave: chave);
        recusada.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        await using WebApplicationFactory<HostAssemblyMarker> voltou = HostComCadastroSemAssinantes();
        ClienteDoRascunhoDeTeste depois = new(fixture) { HostComGeoSubstituido = voltou };

        using HttpResponseMessage resposta = await depois.EnviarAsync(Conta, HttpMethod.Post, ClienteDoRascunhoDeTeste.Rota, DocumentoComAssinantes, chave: chave);

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableContent);
        (await ClienteDoRascunhoDeTeste.Corpo(resposta)).ToString().Should().Contain("/cronograma/fases/0/assinantes/0");
    }

    private static async Task ConferirIndisponibilidadeAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        JsonElement corpo = await ClienteDoRascunhoDeTeste.Corpo(resposta);
        corpo.GetProperty("code").GetString().Should().Be(Codigo);
        corpo.ToString().Should().NotContain("identidade-interna").And.NotContain("conta-ficticia").And.NotContain("errors");
    }

    private WebApplicationFactory<HostAssemblyMarker> HostSemServidorDeIdentidade()
    {
        IConfigurationManager<OpenIdConnectConfiguration> semResposta = Substitute.For<IConfigurationManager<OpenIdConnectConfiguration>>();
        semResposta.GetConfigurationAsync(Arg.Any<CancellationToken>()).Returns<Task<OpenIdConnectConfiguration>>(
            _ => throw new InvalidOperationException("IDX20803: Unable to obtain configuration from 'http://identidade-interna/.well-known/openid-configuration'."));
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(TiposDeFase()));
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opcoes => opcoes.ConfigurationManager = semResposta);
        }));
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComCadastroSemAssinantes()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs([]);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(TiposDeFase()));
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
        }));
    }

    private static ITipoFaseReader TiposDeFase()
    {
        ITipoFaseReader tipos = Substitute.For<ITipoFaseReader>();
        tipos.ListarVivasPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new TipoFaseView(Guid.CreateVersion7(), "INSCRICAO", "Inscrição", null, false, false, null, true, false, false, "NO_EDITAL")]);
        return tipos;
    }

    private async Task<int> ContarAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>().RascunhosDeProcessosSeletivos.IgnoreQueryFilters().CountAsync();
    }
}
