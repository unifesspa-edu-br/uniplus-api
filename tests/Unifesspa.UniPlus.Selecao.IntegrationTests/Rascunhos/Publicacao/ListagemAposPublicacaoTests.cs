namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Paginacao;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class ListagemAposPublicacaoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private readonly string _nome = $"Rascunho da listagem {Guid.NewGuid():N}";
    private readonly string _conta = $"conta.teste.{Guid.NewGuid():N}";

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await DescarteDosRascunhosDaListagem.RemoverAsync(banco, banco.RascunhosDeProcessosSeletivos.Where(r => r.Nome == _nome));
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, _conta);
    }

    [Fact]
    public async Task Listar_RascunhoPublicado_DeixaDeAparecerESeusLinksRespondemAntesDaPublicacao()
    {
        string conta = _conta;
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture);
        await cenario.ConcederConfigurarEPublicarAsync(conta, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(conta, documento => documento["identificacao"]!["nome"] = _nome);
        JsonElement? item = await EncontrarAsync(cenario.Cliente, conta, rascunho.Id);
        item.Should().NotBeNull();
        await ConferirLinksAsync(cenario.Cliente, conta, item!.Value);
        using HttpResponseMessage publicacao = await cenario.PublicarAsync(conta, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());
        (await EncontrarAsync(cenario.Cliente, conta, rascunho.Id)).Should().BeNull();
    }

    private static async Task ConferirLinksAsync(ClienteDoRascunhoDeTeste cliente, string conta, JsonElement item)
    {
        JsonElement links = item.GetProperty("_links");
        foreach (string nome in new[] { "self", "conformidade", "conformidade_legal" })
        {
            string endereco = links.GetProperty(nome).GetString()!;
            using HttpResponseMessage resposta = await cliente.EnviarAsync(conta, HttpMethod.Get, endereco);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, $"o link {nome} deve responder: {await resposta.Content.ReadAsStringAsync()}");
        }
    }

    private static async Task<JsonElement?> EncontrarAsync(ClienteDoRascunhoDeTeste cliente, string conta, Guid id)
    {
        string? endereco = ClienteDoRascunhoDeTeste.Rota;
        while (endereco is not null)
        {
            using HttpResponseMessage resposta = await cliente.EnviarAsync(conta, HttpMethod.Get, endereco);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK);
            foreach (JsonElement item in (await ClienteDoRascunhoDeTeste.Corpo(resposta)).EnumerateArray())
                if (item.GetProperty("id").GetGuid() == id)
                    return item;
            string? proximo = LinkDePaginacao.Proximo(resposta);
            endereco = proximo is null ? null : new Uri(proximo, UriKind.Absolute).PathAndQuery;
        }
        return null;
    }
}
