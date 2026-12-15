namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(CascadingCollection.Name)]
public sealed class ComposicaoDaBancaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task ObterNaFase_ComPermissao_RetornaComposicaoSemIdentidadeTecnica()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, diasDeVigencia: 3650);
        Guid designacaoId = await IncluirAsync(cenario);
        string conta = await ConcederAsync();
        using HttpClient cliente = fixture.Factory.CreateClient();
        string caminho = $"/api/selecao/processos-seletivos/{cenario.ProcessoId}/fases/{cenario.Banca.FaseId}/bancas/{cenario.Banca.BancaId}/composicao";
        using HttpRequestMessage pedido = CriarPedido(caminho, conta);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        ConferirResposta(corpo, designacaoId, cenario.Presidencia.Id, cenario.VicePresidencia.Id);
    }

    private static async Task<Guid> IncluirAsync(CenarioDeDesignacaoParaAutorizacao cenario)
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(cenario.Banca.BancaId, new PessoaDaBanca("emissor-tecnico", "conta-tecnica", "Integrante"),
            TitularidadeNaBanca.Titular, FuncaoNaBanca.Integrante, DateTimeOffset.UtcNow);
        cenario.Contexto.Set<DesignacaoNaBanca>().Add(designacao);
        await cenario.Contexto.SaveChangesAsync();
        return designacao.Id;
    }

    private static void ConferirResposta(string corpo, Guid designacaoId, Guid presidenciaId, Guid vicePresidenciaId)
    {
        using JsonDocument json = JsonDocument.Parse(corpo);
        JsonElement[] designacoes = [.. json.RootElement.GetProperty("designacoes").EnumerateArray()];
        designacoes.Select(d => d.GetProperty("designacaoId").GetGuid())
            .Should().BeEquivalentTo([designacaoId, presidenciaId, vicePresidenciaId]);
        JsonElement linha = designacoes.Single(d => d.GetProperty("designacaoId").GetGuid() == designacaoId);
        ConferirCodigoERotulo(linha, "titularidade", "TITULAR", "Titular");
        ConferirCodigoERotulo(linha, "funcao", "INTEGRANTE", "Integrante");
        ConferirCodigoERotulo(linha, "estado", "EM_MONTAGEM", "Em montagem");
        corpo.Should().NotContain("emissor-tecnico").And.NotContain("conta-tecnica").And.NotContain("motivo");
    }

    private static void ConferirCodigoERotulo(JsonElement linha, string campo, string codigo, string rotulo)
    {
        JsonElement valor = linha.GetProperty(campo);
        valor.GetProperty("codigo").GetString().Should().Be(codigo);
        valor.GetProperty("rotulo").GetString().Should().Be(rotulo);
    }

    private static HttpRequestMessage CriarPedido(string caminho, string conta)
    {
        HttpRequestMessage pedido = new(HttpMethod.Get, new Uri(caminho, UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        return pedido;
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
