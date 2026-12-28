namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

[Collection(CascadingCollection.Name)]
public sealed class TermosSemArmazenamentoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Sem credenciais dos termos, a API lista portarias e recusa o envio sem gravar")]
    public async Task Iniciar_SemCredenciais_RecusaSemGravarEListaPortarias()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(
            () => ProcessoComUnidadeDasBancas.CriarContexto(fixture.ConnectionString), diasDeVigencia: 3650);
        await using PortariaNoHost host = new(fixture, ApiSemCredenciais());
        string conta = await host.ContaNaUnidadeAsync(UnidadesDeTeste.Ceps.OrigemId);
        Guid portaria = await CadastrarPortariaAsync(host, c, conta);
        using HttpResponseMessage resposta = await host.EnviarAsync(HttpMethod.Post, c.ProcessoId, $"portarias/{portaria}/termos", conta, new { tamanhoBytes = 100 });
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        using JsonDocument problema = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        problema.RootElement.GetProperty("code").GetString().Should().Be("uniplus.selecao.portaria.armazenamento_dos_termos_indisponivel");
        (await c.Contexto.Set<TermoAssinadoDaBanca>().AsNoTracking().CountAsync(t => t.PortariaId == portaria)).Should().Be(0);
        using HttpResponseMessage lista = await host.EnviarAsync(HttpMethod.Get, c.ProcessoId, "portarias", conta);
        lista.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private WebApplicationFactory<HostAssemblyMarker> ApiSemCredenciais() => fixture.Factory.WithWebHostBuilder(
        construtor => construtor.ConfigureAppConfiguration((_, configuracao) => configuracao.AddInMemoryCollection(
            new Dictionary<string, string?> { ["TermosDaBanca:AccessKey"] = "", ["TermosDaBanca:SecretKey"] = "" })));

    private static async Task<Guid> CadastrarPortariaAsync(PortariaNoHost host, CenarioDeDesignacaoParaAutorizacao c, string conta)
    {
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        string corpo = await host.ExigirAsync(HttpMethod.Post, c.ProcessoId, "portarias", conta, new
        {
            numero = "30/2026",
            data = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1),
            analises = new[] { banca.BancaId },
        });
        return PortariaNoHost.Identificador(corpo);
    }
}
