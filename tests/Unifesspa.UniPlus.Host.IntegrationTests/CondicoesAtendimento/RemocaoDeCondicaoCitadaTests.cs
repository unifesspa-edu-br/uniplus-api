namespace Unifesspa.UniPlus.Host.IntegrationTests.CondicoesAtendimento;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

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
public sealed class RemocaoDeCondicaoCitadaTests(MonolitoPostgresFixture fixture)
{
    private const string Conta = "conta_ficticia_exclui_condicao";

    [Fact]
    public async Task Remover_ProcessoNaoPublicadoCitaCondicao_RetornaConflitoEPreservaCadastro()
    {
        CondicaoAtendimentoEspecializado condicao = await SemearCondicaoAsync();
        string identificador = await SemearProcessoAsync(condicao);
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, condicao.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        JsonElement problema = await resposta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("code").GetString().Should().Be("uniplus.configuracao.condicao_atendimento.remocao_bloqueada_por_processo_seletivo");
        problema.GetProperty("detail").GetString().Should().NotContain(identificador).And.Contain("1 processo seletivo não publicado");
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, condicao.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemPermissao_RetornaProibidoEPreservaCadastro()
    {
        CondicaoAtendimentoEspecializado condicao = await SemearCondicaoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, condicao.Id, "conta_ficticia_sem_permissao_condicao");
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, condicao.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Remover_SemCitacao_ExcluiCadastro()
    {
        CondicaoAtendimentoEspecializado condicao = await SemearCondicaoAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpResponseMessage resposta = await RemoverAsync(cliente, condicao.Id, Conta);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using HttpResponseMessage consulta = await ConsultarAsync(cliente, condicao.Id);
        consulta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static Task<HttpResponseMessage> ConsultarAsync(HttpClient cliente, Guid id) =>
        cliente.GetAsync(new Uri($"/api/configuracao/condicoes-atendimento/{id}", UriKind.Relative));

    private static async Task<HttpResponseMessage> RemoverAsync(HttpClient cliente, Guid id, string conta)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Delete, new Uri($"/api/configuracao/admin/condicoes-atendimento/{id}", UriKind.Relative));
        pedido.Headers.Add("Authorization", $"{TestAuthHandler.AuthorizationScheme} {TestAuthHandler.TokenValue}");
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return await cliente.SendAsync(pedido);
    }

    private async Task<CondicaoAtendimentoEspecializado> SemearCondicaoAsync()
    {
        await ConcessaoParaManterCondicoes.ConcederAsync(fixture.Factory.Services, Conta);
        CondicaoAtendimentoEspecializado condicao = CondicaoAtendimentoEspecializado.Criar($"COND_{Guid.NewGuid():N}"[..15].ToUpperInvariant(), "Condição de teste", null).Value!;
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(condicao);
        await banco.SaveChangesAsync();
        return condicao;
    }

    private async Task<string> SemearProcessoAsync(CondicaoAtendimentoEspecializado condicao)
    {
        string identificador = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("Processo de teste", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.InscricaoPropria, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, IdentificadorLegivel.Criar(identificador).Value!);
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar([CondicaoOfertada.Criar(condicao.Id, condicao.Codigo.Valor, condicao.Nome)], [], []).Value!;
        processo.DefinirAtendimentoEspecializado(atendimento).IsSuccess.Should().BeTrue();
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.Add(processo);
        await banco.SaveChangesAsync();
        return identificador;
    }
}
