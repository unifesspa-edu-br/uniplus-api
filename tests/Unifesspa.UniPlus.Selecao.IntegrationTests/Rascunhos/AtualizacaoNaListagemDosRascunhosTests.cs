namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class AtualizacaoNaListagemDosRascunhosTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Rota = ClienteDoRascunhoDeTeste.Rota;
    private readonly string _conta = $"conta.teste.{Guid.NewGuid():N}";
    private readonly string _codigo = $"U{Guid.NewGuid():N}"[..11].ToUpperInvariant();
    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2030, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private Guid _unidade;

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await DescarteDosRascunhosDaListagem.RemoverAsync(banco, banco.RascunhosDeProcessosSeletivos.Where(r => r.UnidadeAdministradoraOrigemId == _unidade));
        await banco.UnidadesIdentificadoresHistorico.Where(h => h.UnidadeId == _unidade).ExecuteDeleteAsync();
        await banco.Unidades.Where(u => u.Id == _unidade).ExecuteDeleteAsync();
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, _conta);
    }

    [Fact]
    public async Task Listar_SubstituicaoAceita_AtualizaInstanteERevisaoIgualAoETag()
    {
        _unidade = await CriarUnidadeAsync();
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await cliente.ConcederAsync(_conta, _unidade);
        Guid id = await cliente.CriarAsync(_conta, _codigo);
        JsonElement antes = await ResumoAsync(cliente);
        antes.GetProperty("atualizadoEm").GetDateTimeOffset().Should().Be(_relogio.GetUtcNow());
        _relogio.Advance(TimeSpan.FromHours(1));
        await SubstituirAsync(cliente, id);
        await ConferirAtualizacaoAsync(cliente, id);
    }

    private async Task SubstituirAsync(ClienteDoRascunhoDeTeste cliente, Guid id)
    {
        using HttpResponseMessage put = await cliente.EnviarAsync(_conta, HttpMethod.Put, $"{Rota}/{id}",
            ClienteDoRascunhoDeTeste.Documento(_codigo, "Novo nome"), ifMatch: "\"1\"");
        put.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task ConferirAtualizacaoAsync(ClienteDoRascunhoDeTeste cliente, Guid id)
    {
        JsonElement depois = await ResumoAsync(cliente);
        using HttpResponseMessage leitura = await cliente.EnviarAsync(_conta, HttpMethod.Get, $"{Rota}/{id}");
        leitura.StatusCode.Should().Be(HttpStatusCode.OK);
        leitura.Headers.ETag!.Tag.Should().Be($"\"{depois.GetProperty("revisao").GetInt32()}\"");
        depois.GetProperty("revisao").GetInt32().Should().Be(2);
        depois.GetProperty("atualizadoEm").GetDateTimeOffset().Should().Be(_relogio.GetUtcNow());
    }

    private async Task<JsonElement> ResumoAsync(ClienteDoRascunhoDeTeste cliente)
    {
        using HttpResponseMessage resposta = await cliente.EnviarAsync(_conta, HttpMethod.Get, Rota);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ClienteDoRascunhoDeTeste.Corpo(resposta)).EnumerateArray().Single();
    }

    private WebApplicationFactory<HostAssemblyMarker> CriarHost() => fixture.Factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(servicos => servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<TimeProvider>(_relogio))));

    private async Task<Guid> CriarUnidadeAsync()
    {
        Unidade unidade = Unidade.Criar("Unidade fictícia", new IdentificadoresDaUnidade(_codigo.ToLowerInvariant(), _codigo, _codigo, null),
            new CidadeDaUnidade("1504208", "Marabá", "PA"), new VigenciaDaUnidade(new DateOnly(2020, 1, 1), null),
            null, TipoUnidade.Centro, true).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        _unidade = unidade.Id;
        banco.Unidades.Add(unidade);
        await banco.SaveChangesAsync();
        return unidade.Id;
    }
}
