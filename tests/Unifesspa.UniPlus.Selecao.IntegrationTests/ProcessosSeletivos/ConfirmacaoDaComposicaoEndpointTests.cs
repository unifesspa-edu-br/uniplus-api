namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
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
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Confirmação da composição: designa as pessoas em montagem por uma portaria única no processo (UNI-REQ-0276).</summary>
[Collection(CascadingCollection.Name)]
public sealed class ConfirmacaoDaComposicaoEndpointTests(CascadingFixture fixture)
{
    private const string Portaria = "portaria  21/2026";
    private const string PortariaNormalizada = "PORTARIA 21/2026";

    [Fact]
    public async Task Confirmar_BancaDaEtapaConforme_DesignaAsLinhasEGravaUmaPortaria()
    {
        await using EtapaPreparada e = await PrepararEtapaComPresidenciaAsync();
        CenarioDeDesignacaoParaAutorizacao c = e.Cenario;
        VinculosDaBanca banca = e.Banca;
        string conta = e.Conta;
        using HttpResponseMessage resposta = await ConfirmarNaEtapaAsync(c, banca, conta, Portaria, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().OnlyContain(d => d.PortariaId != null && d.VersaoConfiguracaoId == c.VersaoId);
        (await c.PortariasComNumeroAsync(PortariaNormalizada)).Should().Be(1);
    }

    [Fact]
    public async Task Confirmar_BancaDaFaseSemLinhaEmMontagem_Recusa422SemGravarPortaria()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        string conta = await ConcederAsync();
        using HttpResponseMessage resposta = await ConfirmarNaFaseAsync(c, c.Banca.BancaId, conta, Portaria, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("sem_designacao_em_montagem");
        (await c.PortariasComNumeroAsync(PortariaNormalizada)).Should().Be(0);
    }

    [Fact]
    public async Task Confirmar_NumeroDePortariaVazio_Recusa422NoCampoDoNumero()
    {
        await using EtapaPreparada e = await PrepararEtapaComPresidenciaAsync();
        CenarioDeDesignacaoParaAutorizacao c = e.Cenario;
        VinculosDaBanca banca = e.Banca;
        string conta = e.Conta;
        using HttpResponseMessage resposta = await ConfirmarNaEtapaAsync(c, banca, conta, "   ", Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("portaria_invalida").And.Contain("numeroDaPortaria");
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().OnlyContain(d => d.PortariaId == null);
    }

    [Fact]
    public async Task Confirmar_SemPermissao_Retorna404SemDesignar()
    {
        await using EtapaPreparada e = await PrepararEtapaComPresidenciaAsync();
        CenarioDeDesignacaoParaAutorizacao c = e.Cenario;
        VinculosDaBanca banca = e.Banca;
        using HttpResponseMessage resposta = await ConfirmarNaEtapaAsync(c, banca, Guid.NewGuid().ToString(), Portaria, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().OnlyContain(d => d.PortariaId == null);
    }

    [Fact]
    public async Task Confirmar_BancaInexistenteOuDeOutroProcesso_DevolveARecusaIgual()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        await using CenarioDeDesignacaoParaAutorizacao outro = await CriarCenarioAsync();
        string conta = await ConcederAsync();
        using HttpResponseMessage deOutro = await ConfirmarNaFaseAsync(c, outro.Banca.BancaId, conta, Portaria, Guid.NewGuid().ToString());
        using HttpResponseMessage inexistente = await ConfirmarNaFaseAsync(c, Guid.NewGuid(), conta, Portaria, Guid.NewGuid().ToString());
        deOutro.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(deOutro.StatusCode);
        (await CodigoETituloAsync(inexistente)).Should().Be(await CodigoETituloAsync(deOutro));
        (await outro.PortariasComNumeroAsync(PortariaNormalizada)).Should().Be(0);
    }

    [Fact]
    public async Task Confirmar_RepetidaComAMesmaChave_DevolveAMesmaRespostaSemDuplicar()
    {
        await using EtapaPreparada e = await PrepararEtapaComPresidenciaAsync();
        CenarioDeDesignacaoParaAutorizacao c = e.Cenario;
        VinculosDaBanca banca = e.Banca;
        string conta = e.Conta;
        string chave = Guid.NewGuid().ToString();
        using HttpResponseMessage primeira = await ConfirmarNaEtapaAsync(c, banca, conta, Portaria, chave);
        using HttpResponseMessage repetida = await ConfirmarNaEtapaAsync(c, banca, conta, Portaria, chave);
        repetida.StatusCode.Should().Be(primeira.StatusCode).And.Be(HttpStatusCode.NoContent);
        (await c.PortariasComNumeroAsync(PortariaNormalizada)).Should().Be(1);
        (await c.DesignacoesDaBancaAsync(banca.BancaId)).Should().ContainSingle();
    }

    [Fact]
    public async Task Confirmar_RepetidaComOutraChave_RecusaSemDesignacaoEmMontagem()
    {
        await using EtapaPreparada e = await PrepararEtapaComPresidenciaAsync();
        CenarioDeDesignacaoParaAutorizacao c = e.Cenario;
        VinculosDaBanca banca = e.Banca;
        string conta = e.Conta;
        using HttpResponseMessage primeira = await ConfirmarNaEtapaAsync(c, banca, conta, Portaria, Guid.NewGuid().ToString());
        using HttpResponseMessage segunda = await ConfirmarNaEtapaAsync(c, banca, conta, Portaria, Guid.NewGuid().ToString());
        primeira.StatusCode.Should().Be(HttpStatusCode.NoContent);
        segunda.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await segunda.Content.ReadAsStringAsync()).Should().Contain("sem_designacao_em_montagem");
    }

    private sealed record EtapaPreparada(CenarioDeDesignacaoParaAutorizacao Cenario, VinculosDaBanca Banca, string Conta) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Cenario.DisposeAsync();
    }

    private async Task<EtapaPreparada> PrepararEtapaComPresidenciaAsync()
    {
        CenarioDeDesignacaoParaAutorizacao c = await CriarCenarioAsync();
        VinculosDaBanca banca = await c.BancaDaEtapaAsync();
        await c.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor", Guid.NewGuid().ToString()), FuncaoNaBanca.Presidencia);
        return new EtapaPreparada(c, banca, await ConcederAsync());
    }

    private static async Task<string?> CodigoETituloAsync(HttpResponseMessage resposta)
    {
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return corpo.RootElement.GetProperty("code").GetString() + "|" + corpo.RootElement.GetProperty("title").GetString();
    }

    private Task<HttpResponseMessage> ConfirmarNaFaseAsync(CenarioDeDesignacaoParaAutorizacao c, Guid bancaId, string conta, string numero, string chave) =>
        EnviarAsync(c, $"bancas/{bancaId}/designacoes/confirmacao", conta, numero, chave);

    private Task<HttpResponseMessage> ConfirmarNaEtapaAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, string conta, string numero, string chave) =>
        EnviarAsync(c, $"etapas/{banca.EtapaId}/bancas/{banca.BancaId}/designacoes/confirmacao", conta, numero, chave);

    private async Task<HttpResponseMessage> EnviarAsync(CenarioDeDesignacaoParaAutorizacao c, string caminho, string conta, string numero, string chave)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri($"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{c.Banca.FaseId}/{caminho}", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", chave);
        pedido.Content = JsonContent.Create(new { numeroDaPortaria = numero });
        return await cliente.SendAsync(pedido);
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo, PermissaoSelecao.BancasConsultar.Codigo);
        await ConcessoesDeTeste.ConcederAsync(fixture.Factory.Services, conta, perfil, EscopoDaConcessao.DaUnidade(UnidadesDeTeste.Ceps.OrigemId));
        return conta;
    }

    private Task<CenarioDeDesignacaoParaAutorizacao> CriarCenarioAsync() => CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650);

    private UniPlusDbContext CriarContexto()
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null),
                new AuditableInterceptor(TimeProvider.System, userContext: null)).Options;
        return new MonolitoDbContext(options);
    }
}
