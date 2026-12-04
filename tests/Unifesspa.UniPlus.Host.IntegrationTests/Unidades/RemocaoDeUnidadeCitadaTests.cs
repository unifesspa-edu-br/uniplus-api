namespace Unifesspa.UniPlus.Host.IntegrationTests.Unidades;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Application.Permissoes;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Entities;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.Enums;
using Unifesspa.UniPlus.OrganizacaoInstitucional.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeUnidadeCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_unidade";

    [Fact]
    public async Task Remover_UnidadeDonaDeRascunho_RetornaConflitoSemExporNome()
    {
        Unidade unidade = await SemearAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, unidade.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.organizacao.unidade.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain("1 processo seletivo não publicado").And.NotContain("Nome sigiloso");
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/organizacao/unidades/{unidade.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaUnidade()
    {
        Unidade unidade = await SemearAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, unidade.Id, "conta_ficticia_sem_permissao_unidade");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await cliente.GetAsync(new Uri($"/api/organizacao/unidades/{unidade.Id}", UriKind.Relative));
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Unidade> SemearAsync()
    {
        await ConcessoesDeTeste.ConcederPermissoesAsync(fixture.Factory.Services, Conta, PermissaoOrganizacao.UnidadesManter.Codigo);
        string sufixo = Guid.NewGuid().ToString("N")[..10];
        Unidade unidade = Unidade.Criar("Unidade de teste", new($"unidade-{sufixo}", $"U{sufixo}", $"U{sufixo}", null),
            CidadeDaUnidade.Nenhuma, new VigenciaDaUnidade(new DateOnly(2026, 1, 1), null), null, TipoUnidade.Centro, false).Value!;
        DocumentoDoRascunho documento = DocumentoDoRascunho.Criar("{}", "Nome sigiloso").Value!;
        RascunhoDeProcessoSeletivo rascunho = RascunhoDeProcessoSeletivo.Criar(unidade.Id, documento).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.AddRange(unidade, rascunho);
        await banco.SaveChangesAsync();
        return unidade;
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/organizacao/admin/unidades/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }
}
