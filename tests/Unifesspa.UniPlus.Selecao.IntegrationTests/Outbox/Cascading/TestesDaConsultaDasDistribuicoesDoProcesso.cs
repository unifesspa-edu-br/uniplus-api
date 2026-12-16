namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.ApoioDoCenarioDeIndicadores;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
[Trait("Category", "OutboxCascading")]
public sealed class TestesDaConsultaDasDistribuicoesDoProcesso : IAsyncLifetime
{
    private const string TipoDeMidia = "application/vnd.uniplus.distribuicoes-do-processo.v1+json";
    private readonly CascadingFixture _cenario;
    private readonly ApoioDoCenarioDeIndicadores _apoio;
    private readonly InscricoesDoCenarioDeIndicadores _inscricoes;

    public TestesDaConsultaDasDistribuicoesDoProcesso(CascadingFixture cenario)
    {
        _cenario = cenario;
        _apoio = new(cenario);
        _inscricoes = new(cenario, _apoio);
    }

    public Task InitializeAsync() => _apoio.LimparConcessoesAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Rascunho_Autorizado_RetornaGradeComZerosELinks()
    {
        Guid id = await SemearRascunhoComOpcoesAsync();
        await _apoio.ConcederAsync(Pessoa, id, PermissaoSelecao.ProcessosConfigurar.Codigo);
        using HttpResponseMessage resposta = await _apoio.EnviarAsync(Pessoa, $"{Rota}/{id}/distribuicoes", TipoDeMidia);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Content.Headers.ContentType!.MediaType.Should().Be(TipoDeMidia);
        using JsonDocument documento = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        JsonElement raiz = documento.RootElement;
        raiz.GetProperty("processoSeletivoId").GetGuid().Should().Be(id);
        raiz.GetProperty("_links").GetProperty("self").GetString().Should().Be($"{Rota}/{id}/distribuicoes");
        raiz.GetProperty("_links").GetProperty("processo").GetString().Should().Be($"{Rota}/{id}");
        ConferirContagensZeradas(raiz);
    }

    [Fact]
    public async Task ConsultaAutorizada_RetornaSemETagESemArmazenamento()
    {
        Guid id = await _apoio.SemearPublicadoAsync(nameof(ConsultaAutorizada_RetornaSemETagESemArmazenamento));
        await _apoio.ConcederAsync(Pessoa, id, PermissaoSelecao.ProcessosAcompanhar.Codigo);
        using HttpResponseMessage resposta = await _apoio.EnviarAsync(Pessoa, $"{Rota}/{id}/distribuicoes", TipoDeMidia);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag.Should().BeNull();
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Fact]
    public async Task Consulta_AutenticacaoNegociacaoEPermissao_RespeitaContrato()
    {
        Guid id = await _apoio.SemearRascunhoAsync(nameof(Consulta_AutenticacaoNegociacaoEPermissao_RespeitaContrato));
        await _apoio.ConcederAsync(Pessoa, id, PermissaoSelecao.ProcessosConfigurar.Codigo);
        string rota = $"{Rota}/{id}/distribuicoes";
        using HttpResponseMessage anonimo = await _apoio.EnviarAsync(null, rota, TipoDeMidia);
        using HttpResponseMessage semPermissao = await _apoio.EnviarAsync("distribuicoes.sem.permissao", rota, TipoDeMidia);
        using HttpResponseMessage inexistente = await _apoio.EnviarAsync(Pessoa, $"{Rota}/{Guid.CreateVersion7()}/distribuicoes", TipoDeMidia);
        using HttpResponseMessage naoAceito = await _apoio.EnviarAsync(Pessoa, rota, "application/vnd.uniplus.distribuicoes-do-processo.v9+json");
        anonimo.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        naoAceito.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    [Fact]
    public async Task Consulta_ServidorInscrito_Retorna403()
    {
        Guid id = await _apoio.SemearPublicadoAsync(nameof(Consulta_ServidorInscrito_Retorna403));
        await _apoio.ConcederAsync(SubInscrito, id, PermissaoSelecao.ProcessosAcompanhar.Codigo);
        await _inscricoes.SemearInscricaoAsync(id, PersonasDeTeste.FernandaDrumond, SubInscrito, SituacaoInscricao.Enviada);
        using HttpResponseMessage resposta = await _apoio.EnviarAsync(SubInscrito, $"{Rota}/{id}/distribuicoes", TipoDeMidia);
        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain("impedido_por_inscricao_no_processo");
    }

    private async Task<Guid> SemearRascunhoComOpcoesAsync()
    {
        await using AsyncServiceScope escopo = _cenario.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, _) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(banco, new()
        {
            Nome = $"Distribuições {Guid.CreateVersion7()}",
            Complementar = processo => processo.DefinirOpcoesDeCurso(new(1, false)).IsSuccess.Should().BeTrue(),
        });
        return processo.Id;
    }

    private static void ConferirContagensZeradas(JsonElement raiz)
    {
        JsonElement[] ofertas = [.. raiz.GetProperty("ofertas").EnumerateArray()];
        ofertas.Should().NotBeEmpty();
        foreach (JsonElement oferta in ofertas)
        {
            oferta.GetProperty("opcoes").GetArrayLength().Should().BeGreaterThan(0);
            foreach (JsonElement opcao in oferta.GetProperty("opcoes").EnumerateArray())
            {
                opcao.GetProperty("totalDeInscricoes").GetInt64().Should().Be(0);
                opcao.GetProperty("semModalidadeApurada").GetInt64().Should().Be(0);
                foreach (JsonElement modalidade in opcao.GetProperty("modalidades").EnumerateArray())
                    modalidade.GetProperty("inscricoes").GetInt64().Should().Be(0);
            }
        }
    }
}
