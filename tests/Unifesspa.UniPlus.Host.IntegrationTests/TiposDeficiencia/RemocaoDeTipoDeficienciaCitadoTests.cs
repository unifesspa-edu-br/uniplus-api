namespace Unifesspa.UniPlus.Host.IntegrationTests.TiposDeficiencia;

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
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(MonolitoHostCollection.Name)]
public sealed class RemocaoDeTipoDeficienciaCitadoTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_tipo";

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoCitaTipo_RetornaConflitoEPreservaCadastro()
    {
        TipoDeficiencia tipo = await SemearTipoAsync();
        (_, string identificador) = await SemearProcessoAsync(tipo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_deficiencia.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, tipo.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_ProcessoPublicadoCitaTipo_RetornaConflitoComIdentificador()
    {
        TipoDeficiencia tipo = await SemearTipoAsync();
        (Guid processo, string identificador) = await SemearProcessoAsync(tipo);
        await PublicarAsync(processo);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.tipo_deficiencia.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().Contain(identificador);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, tipo.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaCadastro()
    {
        TipoDeficiencia tipo = await SemearTipoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, "conta_ficticia_sem_permissao_tipo");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, tipo.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemCitacao_ExcluiCadastro()
    {
        TipoDeficiencia tipo = await SemearTipoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, tipo.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, tipo.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, Guid id) =>
        cliente.GetAsync(new Uri($"/api/configuracao/tipos-deficiencia/{id}", UriKind.Relative));

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/tipos-deficiencia/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<TipoDeficiencia> SemearTipoAsync()
    {
        await ConcessaoParaManterCadastro.ConcederAsync(fixture.Factory.Services, Conta, PermissaoConfiguracao.TiposDeficienciaManter);
        string codigo = $"REC_{Guid.NewGuid():N}"[..15].ToUpperInvariant();
        TipoDeficiencia tipo = TipoDeficiencia.Criar(codigo, $"Tipo de teste {codigo}", "Descrição de teste").Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(tipo);
        await banco.SaveChangesAsync();
        return tipo;
    }

    private async Task<(Guid Id, string Identificador)> SemearProcessoAsync(TipoDeficiencia tipo)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoParaRemocaoDeCadastro.Criar(identificador);
        AtendimentoEspecializado atendimento = ProcessoParaRemocaoDeCadastro.AtendimentoComDeficiencia(tipo.Id, tipo.Codigo.Valor, tipo.Nome);
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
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
