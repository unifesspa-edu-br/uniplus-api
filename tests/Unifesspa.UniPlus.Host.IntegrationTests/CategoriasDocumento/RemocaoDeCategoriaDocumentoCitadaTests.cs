namespace Unifesspa.UniPlus.Host.IntegrationTests.CategoriasDocumento;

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
using Unifesspa.UniPlus.Selecao.Domain.Entities;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeCategoriaDocumentoCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_categoria_documento";
    private static readonly Guid Renda = Guid.Parse("ca7e0000-0000-7000-8000-000000000004");
    private static readonly Guid Saude = Guid.Parse("ca7e0000-0000-7000-8000-000000000007");
    private static readonly Guid Residencia = Guid.Parse("ca7e0000-0000-7000-8000-000000000005");
    private static readonly Guid Outros = Guid.Parse("ca7e0000-0000-7000-8000-000000000010");

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoCitaCategoria_RetornaConflitoEPreservaCadastro()
    {
        await ConcederAsync();
        (_, string identificador) = await SemearProcessoAsync(Renda, "RENDA", "Renda");
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Renda, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.categoria_documento.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Renda);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_ProcessoPublicadoCitaCategoria_RetornaConflitoComIdentificador()
    {
        await ConcederAsync();
        (Guid processo, string identificador) = await SemearProcessoAsync(Saude, "SAUDE", "Saúde");
        await PublicarAsync(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Saude, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.categoria_documento.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain(identificador);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Saude);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaCadastro()
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Residencia, "conta_ficticia_sem_permissao_categoria");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Residencia);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemCitacao_ExcluiCadastro()
    {
        await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Outros, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, Outros);
        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private Task ConcederAsync() => ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.CategoriasDocumentoManter);

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, Guid id) =>
        cliente.GetAsync(new Uri($"/api/configuracao/categorias-documento/{id}", UriKind.Relative));

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/categorias-documento/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<(Guid Id, string Identificador)> SemearProcessoAsync(Guid id, string codigo, string nome)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar(identificador);
        processo.DefinirCronogramaFases([ProcessoParaRemocaoDeCadastro.FaseComCategoria(id, codigo, nome)], [], new([])).IsSuccess.Should().BeTrue();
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
