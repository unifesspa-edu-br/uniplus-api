namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// Duas bancas da mesma etapa, de tipos diferentes e com a composição que a configuração declara, confirmadas pela mesma
/// portaria do processo (UNI-REQ-0276): uma só portaria, designações registradas e acesso concedido pela consulta de autorização.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class ConfirmacaoDeDuasBancasDaEtapaEndpointTests(CascadingFixture fixture)
{
    private const FuncaoNaBanca Presidencia = FuncaoNaBanca.Presidencia;
    private const FuncaoNaBanca VicePresidencia = FuncaoNaBanca.VicePresidencia;
    private const FuncaoNaBanca Integrante = FuncaoNaBanca.Integrante;
    private const TitularidadeNaBanca Titular = TitularidadeNaBanca.Titular;
    private const TitularidadeNaBanca Suplente = TitularidadeNaBanca.Suplente;
    private const string Portaria = "portaria  51/2026";
    private const string PortariaNormalizada = "PORTARIA 51/2026";

    [Fact]
    public async Task Confirmar_DuasBancasConformesComAMesmaPortaria_GravaUmaPortariaEDesignaAsDuas()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(CriarContexto, 3650, comSegundaBancaDeEtapa: true);
        (VinculosDaBanca Banca, PessoaDaBanca[] Pessoas) entrevista = await MontarAsync(c, TipoDeBanca.Entrevista, [(Presidencia, Titular)]);
        (VinculosDaBanca Banca, PessoaDaBanca[] Pessoas) hetero = await MontarAsync(c, TipoDeBanca.Heteroidentificacao,
            [(Presidencia, Titular), (VicePresidencia, Titular), (Integrante, Titular), (Integrante, Suplente)]);
        await ConferirSemAcessoAsync(c, entrevista.Banca, entrevista.Pessoas);
        await ConfirmarAsDuasEConferirAsync(c, entrevista, hetero);
    }

    private async Task ConfirmarAsDuasEConferirAsync(CenarioDeDesignacaoParaAutorizacao c,
        (VinculosDaBanca Banca, PessoaDaBanca[] Pessoas) entrevista, (VinculosDaBanca Banca, PessoaDaBanca[] Pessoas) hetero)
    {
        string conta = await ConcederAsync();
        DateTimeOffset antes = DateTimeOffset.UtcNow;
        await ConfirmarAsync(c, entrevista.Banca, conta);
        await ConfirmarAsync(c, hetero.Banca, conta);
        await ConferirPortariaUnicaEAutoriaAsync(c, [entrevista.Banca, hetero.Banca], (conta, antes));
        await ConferirAcessoAsync(c, entrevista.Banca, entrevista.Pessoas);
        await ConferirAcessoAsync(c, hetero.Banca, hetero.Pessoas[..^1]);
        await ConferirSemAcessoAsync(c, hetero.Banca, hetero.Pessoas[^1..]);
    }

    private static async Task<(VinculosDaBanca Banca, PessoaDaBanca[] Pessoas)> MontarAsync(CenarioDeDesignacaoParaAutorizacao c, TipoDeBanca tipo,
        (FuncaoNaBanca Funcao, TitularidadeNaBanca Titularidade)[] linhas)
    {
        VinculosDaBanca banca = await c.BancaDaEtapaAsync(tipo);
        PessoaDaBanca[] pessoas = [.. linhas.Select(_ => new PessoaDaBanca("emissor", Guid.NewGuid().ToString()))];
        for (int i = 0; i < linhas.Length; i++) { await c.IncluirEmMontagemAsync(banca, pessoas[i], linhas[i].Funcao, linhas[i].Titularidade); }
        return (banca, pessoas);
    }

    private static async Task ConferirSemAcessoAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, PessoaDaBanca[] pessoas)
    {
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            (await c.TemDesignacaoNaBancaAsync(banca, pessoa, DateTimeOffset.UtcNow)).Should().BeFalse();
        }
    }

    private static async Task ConferirAcessoAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, PessoaDaBanca[] pessoas)
    {
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            (await c.TemDesignacaoNaBancaAsync(banca, pessoa, DateTimeOffset.UtcNow)).Should().BeTrue();
        }
    }

    private async Task ConfirmarAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca banca, string conta)
    {
        using HttpClient cliente = fixture.Factory.CreateClient();
        using HttpRequestMessage pedido = new(HttpMethod.Post, new Uri(
            $"/api/selecao/processos-seletivos/{c.ProcessoId}/fases/{banca.FaseId}/etapas/{banca.EtapaId}/bancas/{banca.BancaId}/designacoes/confirmacao", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, conta);
        pedido.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());
        pedido.Content = JsonContent.Create(new { numeroDaPortaria = Portaria });
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirPortariaUnicaEAutoriaAsync(CenarioDeDesignacaoParaAutorizacao c, VinculosDaBanca[] bancas,
        (string Conta, DateTimeOffset Antes) autoria)
    {
        (await c.PortariasComNumeroAsync(PortariaNormalizada)).Should().Be(1);
        Guid portaria = (await c.PortariaIdAsync(PortariaNormalizada))!.Value;
        foreach (VinculosDaBanca banca in bancas)
        {
            DesignacaoNaBanca[] linhas = await c.DesignacoesDaBancaAsync(banca.BancaId);
            linhas.Should().NotBeEmpty().And.OnlyContain(l => l.PortariaId == portaria && l.VersaoConfiguracaoId == c.VersaoId);
            linhas.Should().OnlyContain(l => l.DesignadaPorContaId == autoria.Conta && l.DesignadaEm >= autoria.Antes.AddSeconds(-1) && l.DesignadaEm <= DateTimeOffset.UtcNow);
        }
    }

    private async Task<string> ConcederAsync()
    {
        string conta = Guid.NewGuid().ToString();
        Guid perfil = await ConcessoesDeTeste.CriarPerfilAsync(fixture.Factory.Services, PermissaoSelecao.BancasDesignar.Codigo, PermissaoSelecao.BancasConsultar.Codigo);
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
