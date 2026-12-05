namespace Unifesspa.UniPlus.Host.IntegrationTests.TermosConsentimento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Application.Permissoes;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Host.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeTermoConsentimentoCitadoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_remove_termo";
    private const string CodigoProcesso = "uniplus.configuracao.termo_consentimento.remocao_bloqueada_por_processo_seletivo";
    private const string CodigoVersao = "uniplus.configuracao.termo_consentimento.remocao_bloqueada_com_versao_promovida";
    private static readonly DateTimeOffset Instante = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoEVersaoPromovida_RecusaPorProcesso()
    {
        await ConcederAsync();
        (Guid id, string identificador) = await SemearAsync(true, true, false);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, id, Conta);
        JsonElement problema = await ProblemaAsync(resposta, CodigoProcesso);
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
    }

    [Fact]
    public async Task Remover_ProcessoPublicadoEVersaoPromovida_RecusaComIdentificador()
    {
        await ConcederAsync();
        (Guid id, string identificador) = await SemearAsync(true, true, true);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, id, Conta);
        JsonElement problema = await ProblemaAsync(resposta, CodigoProcesso);
        problema.GetProperty("detail").GetString().Should().Contain(identificador);
    }

    [Fact]
    public async Task Remover_SemCitacaoComVersaoPromovida_RecusaPorVersao()
    {
        await ConcederAsync();
        (Guid id, _) = await SemearAsync(true, false, false);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, id, Conta);
        await ProblemaAsync(resposta, CodigoVersao);
    }

    [Fact]
    public async Task Remover_TermoInexistente_RetornaNaoEncontrado()
    {
        await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, Guid.NewGuid(), Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibido()
    {
        (Guid id, _) = await SemearAsync(true, false, false);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, id, "conta_ficticia_sem_permissao_termo");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Remover_SemCitacaoESemVersaoPromovida_Exclui()
    {
        await ConcederAsync();
        (Guid id, _) = await SemearAsync(false, false, false);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private async Task<(Guid Id, string Identificador)> SemearAsync(bool promover, bool citar, bool publicar)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TermoConsentimento termo = TermoConsentimento.Criar($"Termo {Guid.NewGuid():N}", "Texto", "Lei", null).Value!;
        if (promover)
            Promover(termo);
        banco.Add(termo);
        string identificador = $"ps-{Guid.NewGuid():N}";
        if (citar)
            await AdicionarProcessoAsync(banco, termo, identificador, publicar);
        await banco.SaveChangesAsync();
        return (termo.Id, identificador);
    }

    private static void Promover(TermoConsentimento termo)
    {
        termo.MarcarRevisado("revisor", Instante).IsSuccess.Should().BeTrue();
        termo.Promover("revisor", Instante).IsSuccess.Should().BeTrue();
    }

    private static async Task AdicionarProcessoAsync(UniPlusDbContext banco, TermoConsentimento termo, string identificador, bool publicar)
    {
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar(identificador);
        processo.DefinirTermos([ProcessoParaRemocaoDeCadastro.Termo(termo.Id, termo.Versoes.Single().Id)]).IsSuccess.Should().BeTrue();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        if (publicar)
            await banco.Database.ExecuteSqlInterpolatedAsync($"UPDATE selecao.processos_seletivos SET situacao = 'PUBLICADO' WHERE id = {processo.Id}");
    }

    private Task ConcederAsync() => ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.TermosConsentimentoManter);

    private static async Task<JsonElement> ProblemaAsync(HttpResponseMessage resposta, string codigo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be(codigo);
        return problema;
    }

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/termos-consentimento/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }
}
