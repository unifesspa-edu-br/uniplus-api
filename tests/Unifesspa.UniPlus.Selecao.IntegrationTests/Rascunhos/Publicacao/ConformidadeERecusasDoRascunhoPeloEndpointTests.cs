namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class ConformidadeERecusasDoRascunhoPeloEndpointTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_conformidade";
    private const string Marcador = "MARCADOR_TEXTO_FICTICIO";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);

    /// <summary>O cenário desta classe, para a conferência de que o fim de cada teste o descarta.</summary>
    internal CenarioDaPublicacaoDoRascunho Cenario => _cenario;

    /// <summary>Descarta o cenário e, com ele, o host que ele criou, para que as conexões dele com o banco fechem.</summary>
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();

    /// <summary>O mesmo descarte, para quem descarta a classe fora do xUnit; descartar duas vezes não tem efeito.</summary>
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task RegraLegalReprovada_ConsultaEPublicacao_IdentificamAMesmaRegra()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        string codigo = $"REGRA_FICTICIA_{Guid.CreateVersion7():N}".ToUpperInvariant();
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, ObrigatoriedadeLegalNaoAtendidaSeeder.TipoEtapaNaoOfertada);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid regraId = await ObrigatoriedadeLegalNaoAtendidaSeeder.SemearAsync(banco, codigo);
        try { await ConferirRegraAsync(rascunho, codigo); }
        finally { await banco.Database.ExecuteSqlAsync($"UPDATE selecao.obrigatoriedades_legais SET is_deleted = true WHERE id = {regraId}"); }
    }

    private async Task ConferirRegraAsync(RascunhoPronto rascunho, string codigo)
    {
        using HttpResponseMessage consulta = await ConsultarAsync(rascunho.Id, "conformidade-legal?dataReferencia=2026-11-28");
        using HttpResponseMessage publicacao = await _cenario.PublicarAsync(Conta, rascunho);
        consulta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Corpo(consulta)).GetProperty("regras").EnumerateArray().Should().Contain(regra =>
            regra.GetProperty("regraCodigo").GetString() == codigo && !regra.GetProperty("aprovada").GetBoolean());
        publicacao.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await Corpo(publicacao);
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.conformidade_legal_insuficiente");
        problema.GetProperty("detail").GetString().Should().Contain(codigo);
    }

    [Fact]
    public async Task TextoDigitado_ConformidadeLegalERecusaDaPublicacao_NaoRepetemTexto()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, InserirTextoRecusado);
        using HttpResponseMessage legal = await ConsultarAsync(rascunho.Id, "conformidade-legal?dataReferencia=2026-11-28");
        using HttpResponseMessage publicacao = await _cenario.PublicarAsync(Conta, rascunho);
        legal.StatusCode.Should().Be(HttpStatusCode.OK);
        publicacao.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await legal.Content.ReadAsStringAsync()).Should().NotContain(Marcador);
        (await publicacao.Content.ReadAsStringAsync()).Should().NotContain(Marcador);
        (await Corpo(publicacao)).GetProperty("errors").EnumerateArray().Should().NotBeEmpty();
    }

    [Fact]
    public async Task TextoDigitadoEmTipoInexistente_ConformidadeLegal_NaoRepeteTextoNaRecusa()
    {
        string documento = $$"""{ "formato": "uniplus.selecao.configuracao", "versaoFormato": 1, "identificacao": { "nome": "{{Marcador}}", "unidadeAdministradoraCodigo": "CEPS", "tipoProcessoCodigo": "{{Marcador}}" } }""";
        Guid id = await _cenario.Cliente.CriarComDocumentoAsync(Conta, documento);
        using HttpResponseMessage resposta = await ConsultarAsync(id, "conformidade-legal?dataReferencia=2026-11-28");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(Marcador);
        (await Corpo(resposta)).GetProperty("errors").EnumerateArray().Should().NotBeEmpty();
    }

    private static void InserirTextoRecusado(JsonObject documento)
    {
        documento["identificacao"]!["nome"] = Marcador;
        documento["cronograma"]!["fases"]![0]!["tipoFaseCodigo"] = Marcador;
    }

    [Fact]
    public async Task ContaQueGravouRascunho_Paineis_NaoExibemIdentificador()
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = HostComAssinante();
        ClienteDoRascunhoDeTeste cliente = new(fixture) { HostComGeoSubstituido = host };
        await using CenarioDaPublicacaoDoRascunho cenario = new(fixture, cliente);
        RascunhoPronto rascunho = await cenario.CriarRascunhoCompletoAsync(Conta, documento =>
            documento["cronograma"]!["fases"]![0]!["assinantes"] = new JsonArray(Conta));
        (await cliente.DocumentoGuardadoAsync(rascunho.Id)).ToJsonString().Should().Contain(Conta);
        using HttpResponseMessage painel = await cliente.EnviarAsync(Conta, HttpMethod.Get, $"{Rota}/{rascunho.Id}/conformidade");
        using HttpResponseMessage legal = await cliente.EnviarAsync(Conta, HttpMethod.Get, $"{Rota}/{rascunho.Id}/conformidade-legal?dataReferencia=2026-11-28");
        painel.StatusCode.Should().Be(HttpStatusCode.OK);
        legal.StatusCode.Should().Be(HttpStatusCode.OK);
        (await painel.Content.ReadAsStringAsync()).Should().NotContain(Conta);
        (await legal.Content.ReadAsStringAsync()).Should().NotContain(Conta);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComAssinante()
    {
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(default!, default).ReturnsForAnyArgs(
            [new AssinanteView(Conta, "Pessoa fictícia", UnidadesDeTeste.Ceps.OrigemId, true, true)]);
        return _cenario.HostProprio!.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes))));
    }

    [Fact]
    public async Task UnidadeDoDocumentoDiferenteDaLinha_Publicacao_RespondeCodigoETituloPublicos()
    {
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta);
        await TornarUnidadeDoDocumentoDiferenteAsync(rascunho);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await Corpo(resposta);
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.processo_seletivo.unidade_administradora_nao_encontrada");
        problema.GetProperty("title").GetString().Should().Be("Unidade administradora não encontrada, removida ou diferente da unidade do rascunho");
    }

    private async Task TornarUnidadeDoDocumentoDiferenteAsync(RascunhoPronto rascunho)
    {
        rascunho.Documento["identificacao"]!["unidadeAdministradoraCodigo"] = "CGA";
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        string documento = rascunho.Documento.ToJsonString();
        await banco.RascunhosDeProcessosSeletivos.Where(r => r.Id == rascunho.Id)
            .ExecuteUpdateAsync(atualizar => atualizar.SetProperty(r => r.Documento, documento));
    }

    private Task<HttpResponseMessage> ConsultarAsync(Guid id, string sufixo) =>
        _cenario.Cliente.EnviarAsync(Conta, HttpMethod.Get, $"{Rota}/{id}/{sufixo}");
}
