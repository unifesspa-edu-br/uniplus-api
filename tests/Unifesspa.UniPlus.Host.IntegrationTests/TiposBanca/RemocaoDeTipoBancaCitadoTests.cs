namespace Unifesspa.UniPlus.Host.IntegrationTests.TiposBanca;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeTipoBancaCitadoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_tipo_banca";
    private static readonly Guid Entrevista = Guid.Parse("019fee20-7000-7000-8000-000000000002");
    private static readonly Guid Redacao = Guid.Parse("019fee20-7000-7000-8000-000000000003");
    private static readonly Guid Heteroidentificacao = Guid.Parse("019fee20-7000-7000-8000-000000000005");
    private static readonly Guid Biopsicossocial = Guid.Parse("019fee20-7000-7000-8000-000000000006");

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoCitaTipo_RetornaConflitoEPreservaCadastro()
    {
        await ConcederAsync();
        (_, string identificador) = await SemearProcessoAsync(Entrevista, TipoDeBanca.Entrevista);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Entrevista, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_banca.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Entrevista);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_ProcessoPublicadoCitaTipo_RetornaConflitoComIdentificador()
    {
        await ConcederAsync();
        (Guid processo, string identificador) = await SemearProcessoAsync(Redacao, TipoDeBanca.CorrecaoDeRedacoes);
        await PublicarAsync(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Redacao, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_banca.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain(identificador);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Redacao);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaCadastro()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Heteroidentificacao, "conta_ficticia_sem_permissao_banca");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Heteroidentificacao);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemCitacao_ExcluiCadastro()
    {
        await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Biopsicossocial, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Biopsicossocial);
        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private Task ConcederAsync() => ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.TiposBancaManter);

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, Guid id) =>
        cliente.GetAsync(new Uri($"/api/configuracao/tipos-banca/{id}", UriKind.Relative));

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/tipos-banca/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<(Guid Id, string Identificador)> SemearProcessoAsync(Guid id, TipoDeBanca tipo)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar(identificador);
        processo.DefinirCronogramaFases([ProcessoParaRemocaoDeCadastro.FaseComBanca(id, tipo)], [], new([])).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return (processo.Id, identificador);
    }

    private async Task PublicarAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        await banco.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.processos_seletivos SET situacao = 'PUBLICADO' WHERE id = {processo}");
    }
}
