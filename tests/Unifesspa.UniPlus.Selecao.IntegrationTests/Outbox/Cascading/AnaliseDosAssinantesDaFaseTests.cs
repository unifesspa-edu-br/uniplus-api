namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.AcessoAosDadosDoProcesso;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.HostComAssinantesDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A análise da retificação mostra quem assinava cada fase e quem assina no arquivo, com nome e unidade do cadastro
/// atual; registra quem consultou antes de ler; e avisa quando a fase fica sem assinantes sem impedir o envio.
/// </summary>
[Collection(CascadingCollection.Name)]
public sealed class AnaliseDosAssinantesDaFaseTests(CascadingFixture fixture)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Analisar_RetiradaOssaOuVazia_AvisaSemRecusaEEnvioAceita(bool omitir)
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Analisar_RetiradaOssaOuVazia_AvisaSemRecusaEEnvioAceita));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture))
        using (HttpClient cliente = host.CreateClient())
        {
            await AcrescentarAssinantesAsync(cliente, processo, documento);
            using JsonDocument corpo = await AnalisarAsync(cliente, processo, config => MudarParaRetirada(config, omitir));
            corpo.RootElement.GetProperty("errors").GetArrayLength().Should().Be(0);
            AvisosDe(corpo.RootElement).Should().Equal(CodigosDeAvisoDeConformidade.FaseFicaSemAssinantes);
            await EnviarRetiradaAsync(cliente, processo, omitir);
        }
    }

    [Fact]
    public async Task Analisar_ItemPublicado_RecusaNoLugarDoAviso()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Analisar_ItemPublicado_RecusaNoLugarDoAviso));
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture))
        using (HttpClient cliente = host.CreateClient())
        {
            await AcrescentarAssinantesAsync(cliente, processo.ProcessoId, await processo.NovoDocumentoAsync());
            await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
            using JsonDocument corpo = await AnalisarAsync(cliente, processo.ProcessoId, config => MudarParaRetirada(config, omitir: true));
            corpo.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
                erro.GetProperty("code").GetString() == "uniplus.selecao.retificacao.item_executado_com_assinatura_alterada");
            corpo.RootElement.GetProperty("avisos").GetArrayLength().Should().Be(0);
        }
    }

    [Fact]
    public async Task Analisar_TrocaDeAssinantes_MostraAntesEAgoraComNomeEUnidade()
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Analisar_TrocaDeAssinantes_MostraAntesEAgoraComNomeEUnidade));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture))
        using (HttpClient cliente = host.CreateClient())
        {
            await AcrescentarAssinantesAsync(cliente, processo, documento);
            using JsonDocument corpo = await AnalisarAsync(cliente, processo, config => Fase(config)["assinantes"] = new JsonArray(ContaB, ContaA));
            corpo.RootElement.GetProperty("errors").GetArrayLength().Should().Be(0);
            corpo.RootElement.GetRawText().Should().NotContain(ContaA).And.NotContain(ContaB);
            ExigirTroca(corpo.RootElement);
            ExigirRegistroPermitidoDoProcesso(host, processo);
        }
    }

    [Fact]
    public async Task Analisar_InclusaoDeAssinantes_MostraAntesVazioEAgoraComNomes()
    {
        (HttpClient original, Guid processo, _) = await PublicadoAsync(fixture, nameof(Analisar_InclusaoDeAssinantes_MostraAntesVazioEAgoraComNomes));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture))
        using (HttpClient cliente = host.CreateClient())
        {
            using JsonDocument corpo = await AnalisarAsync(cliente, processo, config => Fase(config)["assinantes"] = new JsonArray(ContaA, ContaB));
            corpo.RootElement.GetProperty("errors").GetArrayLength().Should().Be(0);
            JsonElement fase = FaseDaAnalise(corpo.RootElement);
            AssinantesDe(fase.GetProperty("antes")).Should().BeEmpty();
            AssinantesDe(fase.GetProperty("agora")).Should().Equal((1, PessoaA, "CEPS"), (2, PessoaB, "CEPS"));
            corpo.RootElement.GetProperty("avisos").GetArrayLength().Should().Be(0);
        }
    }

    [Fact]
    public async Task Analisar_SemPermissao_NaoLeOCadastroNemExpoeAsContas()
    {
        (HttpClient original, Guid processo, _) = await PublicadoAsync(fixture, nameof(Analisar_SemPermissao_NaoLeOCadastroNemExpoeAsContas));
        IAssinanteReader assinantes = CriarCadastro();
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture, assinantes))
        using (HttpClient cliente = host.CreateClient())
        {
            await ExigirAnaliseSemPermissaoAsync(cliente, processo, assinantes);
        }
    }

    [Fact]
    public async Task Analisar_CodigoDesconhecido_MostraSoPosicaoERecusaAtualContinuaIgual()
    {
        (HttpClient original, Guid processo, _) = await PublicadoAsync(fixture, nameof(Analisar_CodigoDesconhecido_MostraSoPosicaoERecusaAtualContinuaIgual));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture))
        using (HttpClient cliente = host.CreateClient())
        {
            using JsonDocument corpo = await AnalisarAsync(cliente, processo, config => Fase(config)["assinantes"] = new JsonArray("conta_inexistente"));
            corpo.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
                erro.GetProperty("code").GetString() == "uniplus.selecao.assinantes.nao_cadastrado");
            ExigirPosicaoSemNome(FaseDaAnalise(corpo.RootElement).GetProperty("agora")[0]);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Analisar_RegistroDeAcessoFalha_IndisponivelSemNomesESemAssinantesDasFases(bool omitir)
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Analisar_RegistroDeAcessoFalha_IndisponivelSemNomesESemAssinantesDasFases));
        using (original) await SemeearComAssinantesAsync(processo, documento);
        IAssinanteReader assinantes = CriarCadastro();
        await using (WebApplicationFactory<HostAssemblyMarker> comFalha = HostComRegistroQueFalha(assinantes))
        using (HttpClient clienteFalha = comFalha.CreateClient())
        {
            await ExigirIndisponivelNoRegistroAsync(clienteFalha, processo, assinantes, omitir);
        }
    }

    [Fact]
    public async Task Analisar_SemAssinantesAlterados_NenhumRegistroPermitido()
    {
        (HttpClient client, Guid processo, _) = await PublicadoAsync(fixture, nameof(Analisar_SemAssinantesAlterados_NenhumRegistroPermitido));
        using (client)
        {
            (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processo);
            MudarOFimDaPrimeiraFase(configuracao, 1);
            using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
            using HttpResponseMessage resposta = await client.SendAsync(pedido);
            resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
            new DecisoesDeAcessoRegistradas(fixture).DosDados(processo, PermissaoSelecao.ProcessosConfigurar)
                .Where(r => r.Permitido).Should().BeEmpty();
        }
    }

    private static async Task AcrescentarAssinantesAsync(HttpClient cliente, Guid processo, Guid documento)
    {
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<JsonDocument> AnalisarAsync(HttpClient cliente, Guid processo, Action<JsonObject> mudar)
    {
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        mudar(configuracao);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        return JsonDocument.Parse(corpo);
    }

    private async Task EnviarRetiradaAsync(HttpClient cliente, Guid processo, bool omitir)
    {
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        MudarParaRetirada(configuracao, omitir);
        JsonObject corpo = CorpoDa(await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo));
        corpo["numero"] = "001/2026-R2";
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static void MudarParaRetirada(JsonObject configuracao, bool omitir)
    {
        if (omitir) Fase(configuracao).Remove("assinantes");
        else Fase(configuracao)["assinantes"] = new JsonArray();
    }

    private static string[] AvisosDe(JsonElement corpo) =>
        [.. corpo.GetProperty("avisos").EnumerateArray().Select(aviso => aviso.GetProperty("codigo").GetString()!)];

    private static JsonObject Fase(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == ProcessoComResultadosPreliminares.ChaveDaFase)!.AsObject();

    private static JsonElement FaseDaAnalise(JsonElement corpo) => corpo.GetProperty("assinantesDasFases").EnumerateArray()
        .Single(fase => fase.GetProperty("faseChave").GetString() == ProcessoComResultadosPreliminares.ChaveDaFase);

    private static (int Posicao, string? Nome, string? Sigla)[] AssinantesDe(JsonElement lista) =>
        [.. lista.EnumerateArray().Select(assinante => (assinante.GetProperty("posicao").GetInt32(), NomeDe(assinante), SiglaDe(assinante)))];

    private static string? NomeDe(JsonElement assinante) =>
        assinante.TryGetProperty("nome", out JsonElement nome) && nome.ValueKind != JsonValueKind.Null ? nome.GetString() : null;

    private static string? SiglaDe(JsonElement assinante) =>
        assinante.TryGetProperty("unidade", out JsonElement unidade) && unidade.ValueKind != JsonValueKind.Null
            ? unidade.GetProperty("sigla").GetString() : null;

    private static void ExigirTroca(JsonElement corpo)
    {
        JsonElement fase = FaseDaAnalise(corpo);
        AssinantesDe(fase.GetProperty("antes")).Should().Equal((1, PessoaA, "CEPS"), (2, PessoaB, "CEPS"));
        AssinantesDe(fase.GetProperty("agora")).Should().Equal((1, PessoaB, "CEPS"), (2, PessoaA, "CEPS"));
    }

    private static void ExigirPosicaoSemNome(JsonElement assinante)
    {
        assinante.GetProperty("posicao").GetInt32().Should().Be(1);
        (assinante.TryGetProperty("nome", out JsonElement nome) ? nome.ValueKind : JsonValueKind.Null).Should().Be(JsonValueKind.Null);
        (assinante.TryGetProperty("unidade", out JsonElement unidade) ? unidade.ValueKind : JsonValueKind.Null).Should().Be(JsonValueKind.Null);
    }

    private static void ExigirRegistroPermitidoDoProcesso(WebApplicationFactory<HostAssemblyMarker> host, Guid processo)
    {
        RegistroDecisaoAcesso registro = host.Services.GetRequiredService<RegistroDeDecisoesDeTeste>().Registrados
            .Where(r => r.ProcessoId == processo && r.Permissao == PermissaoSelecao.ProcessosConfigurar.Codigo && r.ResourceId is not null).Single();
        registro.Permitido.Should().BeTrue();
        registro.ResourceTipo.Should().Be(ResourceTiposSelecao.ProcessoSeletivo);
        registro.ResourceId.Should().Be(processo);
        JsonSerializer.Serialize(registro).Should().NotContain(ContaA).And.NotContain(ContaB).And.NotContain(PessoaA).And.NotContain(PessoaB);
    }

    private static async Task ExigirAnaliseSemPermissaoAsync(HttpClient cliente, Guid processo, IAssinanteReader assinantes)
    {
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        pedido.Headers.Remove(TestAuthHandler.RolesHeader);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "conta_" + Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, corpo);
        corpo.Should().NotContain(ContaA).And.NotContain(ContaB).And.NotContain("assinantes");
        await assinantes.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }

    private async Task SemeearComAssinantesAsync(Guid processo, Guid documento)
    {
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(fixture);
        using HttpClient cliente = host.CreateClient();
        await AcrescentarAssinantesAsync(cliente, processo, documento);
    }

    private WebApplicationFactory<HostAssemblyMarker> HostComRegistroQueFalha(IAssinanteReader assinantes) =>
        fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<IRegistroOperacionalRestrito, AcessoAFaseDoProcessoEndpointTests.RegistroQueFalha>());
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(CriarUnidades()));
        }));

    private static async Task ExigirIndisponivelNoRegistroAsync(HttpClient cliente, Guid processo, IAssinanteReader assinantes, bool omitir)
    {
        // Com a omissão a conferência nem lê o cadastro; com a troca ela lê para conferir, e só o registro falha.
        (JsonObject configuracao, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        if (omitir) MudarParaRetirada(configuracao, omitir: true);
        else Fase(configuracao)["assinantes"] = new JsonArray(ContaB, ContaA);
        using HttpRequestMessage pedido = PedidoDeAnaliseDeTeste.Pedido(processo, configuracao, etag);
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable, corpo);
        corpo.Should().Contain("uniplus.autorizacao.registro_de_acesso.falha_ao_gravar");
        corpo.Should().NotContain(ContaA).And.NotContain(ContaB).And.NotContain(PessoaA).And.NotContain(PessoaB).And.NotContain("assinantesDasFases");
        if (omitir) await assinantes.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
    }
}
