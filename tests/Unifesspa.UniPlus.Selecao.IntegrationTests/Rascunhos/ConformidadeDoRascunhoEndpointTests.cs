namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Assertions;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ClienteDoRascunhoDeTeste;

/// <summary>
/// O painel de conformidade e a conformidade legal do rascunho pelo HTTP: sem <c>ETag</c>, com a revisão do rascunho no cabeçalho
/// <c>X-Revisao-Do-Rascunho</c> e <c>Cache-Control: no-store</c>; a recusa de quem não configura na unidade é a do rascunho inexistente
/// e do rascunho já publicado; e a mudança num cadastro citado muda o painel sem mudar a revisão.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ConformidadeDoRascunhoEndpointTests : IAsyncLifetime
{
    private const string Leandro = "leandro.viana";
    private const string Diogo = "diogo.souza";
    private const string CabecalhoDaRevisao = "X-Revisao-Do-Rascunho";

    private readonly CascadingFixture _fixture;
    private readonly ClienteDoRascunhoDeTeste _cliente;

    public ConformidadeDoRascunhoEndpointTests(CascadingFixture fixture)
    {
        _fixture = fixture;
        _cliente = new ClienteDoRascunhoDeTeste(fixture);
    }

    public async Task InitializeAsync()
    {
        foreach (string contaId in new[] { Leandro, Diogo })
        {
            await ConcessoesDeTeste.RemoverDaPessoaAsync(_fixture.Factory.Services, contaId);
        }
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private static string DocumentoComTipo(string tipo) =>
        $$"""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 1, "identificacao": { "nome": "Processo fictício", "unidadeAdministradoraCodigo": "CEPS", "tipoProcessoCodigo": "{{tipo}}" } }""";

    private async Task<HttpResponseMessage> ObterAsync(string conta, Guid id, string sufixo, string? ifNoneMatch = null)
    {
        using HttpClient client = _fixture.Factory.CreateClient();
        using HttpRequestMessage request = Requisicao(conta, HttpMethod.Get, $"{Rota}/{id}/{sufixo}");
        if (ifNoneMatch is not null)
        {
            request.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Parse(ifNoneMatch));
        }

        return await client.SendAsync(request);
    }

    private async Task<string> SemearTipoAsync()
    {
        string tipo = $"TIPO_{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        banco.TiposProcesso.Add(TipoProcesso.Criar(tipo, "Tipo fictício do painel", null).Value!);
        await banco.SaveChangesAsync();

        return tipo;
    }

    private async Task DesativarTipoAsync(string tipo)
    {
        await using AsyncServiceScope escopo = _fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        TipoProcesso cadastro = banco.TiposProcesso.Single(t => t.Codigo == tipo);
        cadastro.Desativar().IsSuccess.Should().BeTrue();
        await banco.SaveChangesAsync();
    }

    [Fact(DisplayName = "O painel do rascunho responde 200 com a revisão no cabeçalho, sem ETag e sem guardar a resposta")]
    public async Task Painel_200ComRevisaoSemETagENoStore()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await _cliente.CriarAsync(Leandro, "CEPS");

        using HttpResponseMessage resposta = await ObterAsync(Leandro, id, "conformidade");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.ETag.Should().BeNull();
        resposta.Headers.GetValues(CabecalhoDaRevisao).Should().Equal("\"1\"");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await Corpo(resposta)).GetProperty("processoSeletivoId").GetGuid().Should().Be(id);
    }

    [Fact(DisplayName = "O painel com If-None-Match igual ao ETag da exportação responde 200 com o corpo, nunca 304")]
    public async Task Painel_ComIfNoneMatchDaExportacao_200ComCorpo()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await _cliente.CriarAsync(Leandro, "CEPS");
        using HttpResponseMessage exportacao = await _cliente.EnviarAsync(Leandro, HttpMethod.Get, $"{Rota}/{id}");

        using HttpResponseMessage resposta = await ObterAsync(Leandro, id, "conformidade", exportacao.Headers.ETag!.Tag);

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.ETag.Should().BeNull();
        resposta.Headers.GetValues(CabecalhoDaRevisao).Should().Equal(exportacao.Headers.ETag!.Tag);
        (await Corpo(resposta)).GetProperty("itens").GetArrayLength().Should().BeGreaterThan(0);
    }

    [Fact(DisplayName = "Desativar o cadastro citado muda o painel para um item pendente e não muda a revisão do rascunho")]
    public async Task CadastroCitadoDesativado_MudaOPainelENaoARevisao()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        string tipo = await SemearTipoAsync();
        Guid id = await _cliente.CriarComDocumentoAsync(Leandro, DocumentoComTipo(tipo));
        using HttpResponseMessage antes = await ObterAsync(Leandro, id, "conformidade");
        await DesativarTipoAsync(tipo);

        using HttpResponseMessage depois = await ObterAsync(Leandro, id, "conformidade");

        depois.StatusCode.Should().Be(HttpStatusCode.OK);
        depois.Headers.GetValues(CabecalhoDaRevisao).Should().Equal(antes.Headers.GetValues(CabecalhoDaRevisao));
        (await TemItemPendenteDoTipoAsync(antes)).Should().BeFalse();
        (await TemItemPendenteDoTipoAsync(depois)).Should().BeTrue();
        using HttpResponseMessage exportacao = await _cliente.EnviarAsync(Leandro, HttpMethod.Get, $"{Rota}/{id}");
        exportacao.Headers.ETag!.Tag.Should().Be(depois.Headers.GetValues(CabecalhoDaRevisao).Single());
    }

    private static async Task<bool> TemItemPendenteDoTipoAsync(HttpResponseMessage painel) =>
        (await Corpo(painel)).GetProperty("itens").EnumerateArray().Any(item =>
            !item.GetProperty("ok").GetBoolean() && item.GetProperty("codigo").GetString()!.Contains(":/identificacao/tipoProcessoCodigo", StringComparison.Ordinal));

    [Theory(DisplayName = "O diagnóstico e o painel apontam as mesmas recusas das opções do dado")]
    [InlineData("24", "24")]
    [InlineData("2023", "2025")]
    public async Task OpcoesInvalidas_DiagnosticoEPainelApontamMesmasCausas(string primeira, string segunda)
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        using HttpResponseMessage criado = await _cliente.EnviarAsync(Leandro, HttpMethod.Post, Rota, DocumentoComOpcoes(primeira, segunda), chave: Guid.CreateVersion7().ToString());
        criado.StatusCode.Should().Be(HttpStatusCode.Created);
        JsonElement corpo = await Corpo(criado);
        EnderecoDosErrosDeTeste.ConferirCadaItem(corpo.GetProperty("diagnosticos"));
        using HttpResponseMessage painel = await ObterAsync(Leandro, corpo.GetProperty("id").GetGuid(), "conformidade");
        ConferirCausasNoPainel(corpo, await Corpo(painel));
    }

    private static string DocumentoComOpcoes(string primeira, string segunda) =>
        $$"""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 1, "identificacao": { "unidadeAdministradoraCodigo": "CEPS" }, "coleta": { "opcoesDosDados": [{ "dadoCodigo": "EDICOES_DO_ENEM", "opcoes": [{ "codigo": "{{primeira}}", "rotulo": "Edição" }, { "codigo": "{{segunda}}", "rotulo": "Edição" }], "quantidadeMaximaDeEscolhas": 3 }] } }""";

    [Fact(DisplayName = "Na substituição do rascunho, cada diagnóstico traz o endereço da página do código dele")]
    public async Task Substituicao_CadaDiagnosticoTrazOEnderecoDoErro()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await _cliente.CriarAsync(Leandro, "CEPS");

        using HttpResponseMessage substituido = await _cliente.EnviarAsync(Leandro, HttpMethod.Put, $"{Rota}/{id}", DocumentoComOpcoes("24", "24"), ifMatch: "\"1\"");

        substituido.StatusCode.Should().Be(HttpStatusCode.OK, await substituido.Content.ReadAsStringAsync());
        EnderecoDosErrosDeTeste.ConferirCadaItem((await Corpo(substituido)).GetProperty("diagnosticos"));
    }

    private static void ConferirCausasNoPainel(JsonElement corpo, JsonElement painel)
    {
        JsonElement itens = painel.GetProperty("itens");
        JsonElement[] causas = [.. corpo.GetProperty("diagnosticos").EnumerateArray().Where(static causa =>
            causa.GetProperty("field").GetString()!.StartsWith("/coleta/opcoesDosDados", StringComparison.Ordinal))];
        causas.Should().NotBeEmpty();
        foreach (JsonElement causa in causas)
        {
            string campo = causa.GetProperty("field").GetString()!;
            itens.EnumerateArray().Should().Contain(item => !item.GetProperty("ok").GetBoolean()
                && item.GetProperty("codigo").GetString()!.EndsWith($":{campo}", StringComparison.Ordinal));
        }
    }

    [Fact(DisplayName = "Quem não configura na unidade e o rascunho inexistente recebem o mesmo 404, no painel e na conformidade legal")]
    public async Task SemPermissaoOuInexistente_404()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        await _cliente.ConcederAsync(Diogo, UnidadesDeTeste.Cga.OrigemId);
        Guid id = await _cliente.CriarAsync(Leandro, "CEPS");
        foreach (string sufixo in new[] { "conformidade", "conformidade-legal" })
        {
            using HttpResponseMessage semPermissao = await ObterAsync(Diogo, id, sufixo);
            using HttpResponseMessage inexistente = await ObterAsync(Diogo, Guid.CreateVersion7(), sufixo);

            semPermissao.StatusCode.Should().Be(HttpStatusCode.NotFound);
            inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await Corpo(semPermissao)).GetProperty("code").GetString().Should().Be((await Corpo(inexistente)).GetProperty("code").GetString());
        }
    }

    [Fact(DisplayName = "O rascunho publicado recebe o mesmo 404 do inexistente, no painel e na conformidade legal")]
    public async Task RascunhoPublicado_404ComoInexistente()
    {
        await using CenarioDaPublicacaoDoRascunho cenario = new(_fixture);
        await cenario.ConcederConfigurarEPublicarAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Leandro);
        using HttpResponseMessage publicacao = await cenario.PublicarAsync(Leandro, rascunho);
        publicacao.StatusCode.Should().Be(HttpStatusCode.Created, await publicacao.Content.ReadAsStringAsync());

        foreach (string sufixo in new[] { "conformidade", "conformidade-legal" })
        {
            await ConferirPublicadoComoInexistenteAsync(rascunho.Id, sufixo);
        }
    }

    private async Task ConferirPublicadoComoInexistenteAsync(Guid id, string sufixo)
    {
        using HttpResponseMessage publicado = await ObterAsync(Leandro, id, sufixo);
        using HttpResponseMessage inexistente = await ObterAsync(Leandro, Guid.CreateVersion7(), sufixo);
        publicado.StatusCode.Should().Be(HttpStatusCode.NotFound);
        inexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Corpo(publicado)).GetProperty("code").GetString().Should().Be((await Corpo(inexistente)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "A conformidade legal do rascunho sem tipo de processo recusa 422 com o tipo ausente")]
    public async Task ConformidadeLegal_SemTipo_422()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        Guid id = await _cliente.CriarAsync(Leandro, "CEPS");

        using HttpResponseMessage resposta = await ObterAsync(Leandro, id, "conformidade-legal?dataReferencia=2026-03-01");

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Corpo(resposta)).GetProperty("errors").EnumerateArray().Should().Contain(
            erro => erro.GetProperty("code").GetString() == "uniplus.selecao.processo_seletivo.tipo_processo_ausente");
    }

    [Fact(DisplayName = "A conformidade legal do rascunho com o tipo declarado responde 200 com a revisão no cabeçalho, sem ETag")]
    public async Task ConformidadeLegal_ComTipo_200ComRevisaoSemETag()
    {
        await _cliente.ConcederAsync(Leandro, UnidadesDeTeste.Ceps.OrigemId);
        string tipo = await SemearTipoAsync();
        Guid id = await _cliente.CriarComDocumentoAsync(Leandro, DocumentoComTipo(tipo));

        using HttpResponseMessage resposta = await ObterAsync(Leandro, id, "conformidade-legal?dataReferencia=2026-03-01");

        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        resposta.Headers.ETag.Should().BeNull();
        resposta.Headers.GetValues(CabecalhoDaRevisao).Should().Equal("\"1\"");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await Corpo(resposta)).GetProperty("processoSeletivoId").GetGuid().Should().Be(id);
    }
}
