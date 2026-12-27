namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Outbox.Cascading;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Kernel.Extensions;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDaImportacaoDeNotasDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesAlteradas;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDasDecisoesPorAplicar;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem.ApoioDoCalculoPelaRota;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisoesPorAplicarAcessoTests(CascadingFixture fixture) : IAsyncLifetime
{
    private const string Leandro = "leandro.decisoes";
    private readonly ApoioDoCalculoPelaRota _apoio = new(fixture);

    public async Task InitializeAsync()
    {
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Marlene);
        await ConcessoesDeTeste.RemoverDaPessoaAsync(fixture.Factory.Services, Leandro);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Theory(DisplayName = "A unidade sem acesso recebe a mesma resposta do item inexistente e a pessoa inscrita é recusada")]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Acessar_OutraUnidadeEPessoaInscrita_Recusa(string metodo)
    {
        ArgumentNullException.ThrowIfNull(metodo);
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarAsync(fixture, host, cenario, 1);
        await ConcederClassificacaoAsync(Leandro);
        await CompararNaoEncontradosAsync(host, cenario, decisao, metodo);
        await VincularInscricaoAsync(cenario.Inscricoes[0]);
        using HttpResponseMessage recusada = await EnviarPedidoAsync(host, metodo, Rota(cenario), decisao.DecisaoId, Marlene);
        recusada.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        await ConferirEfeitosAsync(host, decisao, 0, 0, 0, 0);
    }

    [Theory(DisplayName = "O item que não decide classificação é recusado")]
    [InlineData("GET")]
    [InlineData("POST")]
    public async Task Acessar_ItemSemDecisaoDeClassificacao_Recusa(string metodo)
    {
        ArgumentNullException.ThrowIfNull(metodo);
        Cenario cenario = await _apoio.PrepararComNotasAsync(consultaTambem: true);
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComCalculoDeTeste.Criar(fixture, umaOpcao: true);
        DecisaoDeRecursoSobreNotaEvent decisao = await CriarAsync(fixture, host, cenario, 1);
        await ConcederClassificacaoAsync(Marlene);
        await ConcederAsync(Marlene, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.DocumentosDaFasePublicar);
        Guid item = await ItemDaHomologacaoAsync(fixture.Factory, cenario);
        using HttpResponseMessage resposta = await EnviarPedidoAsync(fixture.Factory, metodo, RotaDosCalculos(cenario, item) + "/decisoes-de-recurso-por-aplicar", decisao.DecisaoId, Marlene);
        JsonElement recusa = await CorpoAsync(resposta, HttpStatusCode.UnprocessableEntity);
        recusa.GetProperty("code").GetString().Should().Be("uniplus.selecao.classificacao.item_sem_decisao_de_classificacao");
        await ConferirEfeitosAsync(host, decisao, 0, 0, 0, 0);
    }

    private async Task ConcederAsync(string conta, Guid unidade, PermissaoSelecao permissao)
    {
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, permissao.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(unidade));
    }

    private async Task ConcederClassificacaoAsync(string conta)
    {
        await ConcederAsync(conta, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.ClassificacaoConsultar);
        await ConcederAsync(conta, UnidadesDeTeste.Ceps.OrigemId, PermissaoSelecao.ClassificacaoCalcular);
    }

    private async Task VincularInscricaoAsync(Guid inscricao)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (await banco.Inscricoes.Where(i => i.Id == inscricao).ExecuteUpdateAsync(s => s
            .SetProperty(i => i.ContaId, Marlene).SetProperty(i => i.EmissorToken, TestAuthHandler.DefaultIssuer))).Should().Be(1);
    }

    private static async Task CompararNaoEncontradosAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario,
        DecisaoDeRecursoSobreNotaEvent decisao, string metodo)
    {
        using HttpResponseMessage semAcesso = await EnviarPedidoAsync(host, metodo, Rota(cenario), decisao.DecisaoId, Leandro);
        string inexistente = RotaDosCalculos(cenario, Guid.CreateVersion7()) + "/decisoes-de-recurso-por-aplicar";
        using HttpResponseMessage ausente = await EnviarPedidoAsync(host, metodo, inexistente, decisao.DecisaoId, Marlene);
        JsonNode primeiro = JsonNode.Parse((await CorpoAsync(semAcesso, HttpStatusCode.NotFound)).GetRawText())!;
        JsonNode segundo = JsonNode.Parse((await CorpoAsync(ausente, HttpStatusCode.NotFound)).GetRawText())!;
        foreach (string campo in new[] { "instance", "traceId" })
        {
            primeiro.AsObject().Remove(campo);
            segundo.AsObject().Remove(campo);
        }
        JsonNode.DeepEquals(primeiro, segundo).Should().BeTrue();
        await ConferirEfeitosAsync(host, decisao, 0, 0, 0, 0);
    }

    private static async Task<HttpResponseMessage> EnviarPedidoAsync(WebApplicationFactory<HostAssemblyMarker> host,
        string metodo, string rota, Guid decisao, string conta)
    {
        using HttpClient cliente = host.CreateClient();
        bool post = metodo == "POST";
        return await EnviarAsync(cliente, post ? HttpMethod.Post : HttpMethod.Get,
            post ? $"{rota}/{decisao}/reenvios" : rota, conta, post ? Guid.NewGuid().ToString() : null);
    }

    private static async Task<Guid> ItemDaHomologacaoAsync(WebApplicationFactory<HostAssemblyMarker> host, Cenario cenario)
    {
        using HttpClient cliente = host.CreateClient();
        JsonElement itens = await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, cenario.Processo.ProcessoId);
        return itens.GetProperty("fases").EnumerateArray().SelectMany(f => f.GetProperty("produtos").EnumerateArray())
            .First(i => i.GetProperty("tipoCodigo").GetString() == HomologacaoDasInscricoesDeTeste.ResultadoDaFase).GetProperty("id").GetGuid();
    }
}
