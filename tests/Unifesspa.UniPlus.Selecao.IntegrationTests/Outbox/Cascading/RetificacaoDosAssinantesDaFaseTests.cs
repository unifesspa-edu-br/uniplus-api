namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoDosAssinantesDaFaseTests(CascadingFixture fixture)
{
    private const string ContaA = "conta_a";
    private const string ContaB = "conta_b";

    [Fact]
    public async Task Retificar_InclusaoDeAssinantesSemItemPublicado_GravaNaOrdemEnviada()
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_InclusaoDeAssinantesSemItemPublicado_GravaNaOrdemEnviada));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost())
        using (HttpClient cliente = host.CreateClient())
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            Fase(configuracao)["assinantes"] = new JsonArray(ContaB, ContaA);
            using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
            (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            Fase(atual)["assinantes"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal(ContaB, ContaA);
        }
    }

    [Fact]
    public async Task Retificar_OmissaoDosAssinantesSemItemPublicado_RetiraAListaDaVersao()
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_OmissaoDosAssinantesSemItemPublicado_RetiraAListaDaVersao));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost())
        using (HttpClient cliente = host.CreateClient())
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
            using HttpResponseMessage inclusao = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            inclusao.StatusCode.Should().Be(HttpStatusCode.NoContent, await inclusao.Content.ReadAsStringAsync());
            await RetirarAssinantesAsync(cliente, processo);
        }
    }

    private async Task RetirarAssinantesAsync(HttpClient cliente, Guid processo)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Fase(atual).Remove("assinantes");
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        JsonObject corpo = CorpoDa(documento);
        corpo["numero"] = "001/2026-R2";
        corpo["configuracao"] = atual;
        using HttpResponseMessage retirada = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        retirada.StatusCode.Should().Be(HttpStatusCode.NoContent, await retirada.Content.ReadAsStringAsync());
        (JsonObject depois, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        Fase(depois).ContainsKey("assinantes").Should().BeFalse();
    }

    [Fact]
    public async Task Retificar_AssinantesDeFaseIniciadaSemItemPublicado_AceitaMudanca()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        OpcoesDoProcessoSeletivoPublicavel opcoes = CenarioDeProcessoComDuasBancas.ProcessoComAnteriorConcluivel(
            nameof(Retificar_AssinantesDeFaseIniciadaSemItemPublicado_AceitaMudanca), agora);
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(fixture, opcoes, agora);
        await PrepararFaseIniciadaAsync(cenario);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(cenario.Relogio);
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, cenario.ProcessoId);
        JsonObject fase = FaseAcrescentada(configuracao);
        fase["assinantes"] = new JsonArray(ContaA, ContaB);
        await RetificarNaDataDoRelogioAsync(cliente, cenario, configuracao);
        (JsonObject depois, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, cenario.ProcessoId);
        FaseAcrescentada(depois)["assinantes"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal(ContaA, ContaB);
    }

    private static async Task RetificarNaDataDoRelogioAsync(HttpClient cliente, CenarioDaRetificacaoAtomica cenario, JsonObject configuracao)
    {
        DateOnly data = DateOnly.FromDateTime(cenario.Relogio!.GetUtcNow().UtcDateTime);
        JsonObject corpo = CorpoDa(await cenario.SemearDocumentoAsync(), data);
        corpo["numero"] = "001/2026-R2";
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, cenario.ProcessoId, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task PrepararFaseIniciadaAsync(CenarioDaRetificacaoAtomica cenario)
    {
        CenarioDeProcessoComDuasBancas apoio = new(fixture);
        await apoio.SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        await apoio.AcrescentarFaseComDuasBancasAsync(configuracao);
        await CenarioDeProcessoComDuasBancas.RetificarAsync(cenario.Cliente, cenario.ProcessoId, await cenario.SemearDocumentoAsync(), configuracao, "001/2026-R1");
        await apoio.ConcluirFaseAnteriorAsync(cenario);
        JsonObject andamento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cenario.Cliente, cenario.ProcessoId);
        JsonNode fase = andamento["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == CenarioDeProcessoComDuasBancas.Fase)!;
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be("EM_ANDAMENTO");
    }

    private static JsonObject FaseAcrescentada(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == CenarioDeProcessoComDuasBancas.Fase)!.AsObject();

    [Fact]
    public async Task Analisar_SemPermissaoEmProcessoComAssinantes_NaoExibeAsContas()
    {
        (HttpClient original, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Analisar_SemPermissaoEmProcessoComAssinantes_NaoExibeAsContas));
        using (original)
        await using (WebApplicationFactory<HostAssemblyMarker> host = CriarHost())
        using (HttpClient cliente = host.CreateClient())
        {
            (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
            Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
            using HttpResponseMessage inclusao = await EnviarComAConfiguracaoAsync(cliente, processo, documento, configuracao);
            inclusao.StatusCode.Should().Be(HttpStatusCode.NoContent, await inclusao.Content.ReadAsStringAsync());
            await ConferirAcessoNegadoAsync(cliente, processo);
        }
    }

    private static async Task ConferirAcessoNegadoAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = await PedidoDeAnaliseDeTeste.PedidoAsync(cliente, processo);
        pedido.Headers.Remove(TestAuthHandler.RolesHeader);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "conta_" + Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        corpo.Should().NotContain(ContaA).And.NotContain(ContaB).And.NotContain("assinantes");
    }

    [Fact]
    public async Task Retificar_AssinantesDeItemPublicado_RecusaSemGravarESemExporContas()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Retificar_AssinantesDeItemPublicado_RecusaSemGravarESemExporContas));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
        Guid documento = await processo.NovoDocumentoAsync();
        (string[] Versoes, string[] Motivos, string[] Atos, string[] Documentos, string Situacao, string[] Mensagens) antes =
            await RetratoDaAnaliseNoBanco.LerAsync(fixture, processo.ProcessoId);
        (int Processos, int Divulgacoes, int Mensagens) contagens = await ContagensAsync(processo.ProcessoId);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo.ProcessoId, documento, configuracao);
        await ConferirRecusaAsync(resposta);
        (await RetratoDaAnaliseNoBanco.LerAsync(fixture, processo.ProcessoId)).Should().BeEquivalentTo(antes);
        (await ContagensAsync(processo.ProcessoId)).Should().Be(contagens);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("uniplus.selecao.retificacao.item_executado_com_assinatura_alterada").And.NotContain(ContaA).And.NotContain(ContaB);
    }

    private async Task<(int Processos, int Divulgacoes, int Mensagens)> ContagensAsync(Guid processo)
    {
        (int processos, int divulgacoes) = await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services,
            async banco => (await banco.ProcessosSeletivos.CountAsync(item => item.Id == processo),
                await banco.CertamesDivulgados.CountAsync(item => item.Id == processo)));
        int mensagens = await EstadoDaRetificacaoNoBanco.MensagensPendentesQueCitamAsync(fixture.Factory.Services, processo);
        return (processos, divulgacoes, mensagens);
    }

    [Fact]
    public async Task Retificar_ItemPublicado_IdentificaAFaseNaRecusa()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(Retificar_ItemPublicado_IdentificaAFaseNaRecusa));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        JsonObject fase = Fase(configuracao);
        string codigo = fase["tipoFaseCodigo"]!.GetValue<string>();
        int indice = configuracao["cronograma"]!["fases"]!.AsArray().IndexOf(fase);
        fase["assinantes"] = new JsonArray(ContaA, ContaB);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo.ProcessoId, await processo.NovoDocumentoAsync(), configuracao);
        IReadOnlyList<CorpoDoCronogramaComMarca.ErroDaRecusa> erros = await CorpoDoCronogramaComMarca.ErrosDaRecusaAsync(resposta);
        CorpoDoCronogramaComMarca.ErroDaRecusa erro = erros.Single(item => item.Codigo == "uniplus.selecao.retificacao.item_executado_com_assinatura_alterada");
        erro.Campo.Should().Be($"/cronograma/fases/{indice}/assinantes");
        erro.Identificadores.Should().Equal(new CorpoDoCronogramaComMarca.ItemIdentificado("fases", codigo));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Retificar_RetiradaOuReordenacaoComItemPublicado_Recusa(bool retirar)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComAssinantesAsync(nameof(Retificar_RetiradaOuReordenacaoComItemPublicado_Recusa));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        if (retirar) Fase(configuracao).Remove("assinantes");
        else Fase(configuracao)["assinantes"] = new JsonArray(ContaB, ContaA);
        using HttpResponseMessage resposta = await EnviarSegundaRetificacaoAsync(cliente, processo, configuracao);
        await ConferirRecusaAsync(resposta);
    }

    [Fact]
    public async Task Retificar_ListaIdenticaComItemPublicado_AceitaOutraMudanca()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComAssinantesAsync(nameof(Retificar_ListaIdenticaComItemPublicado_AceitaOutraMudanca));
        await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        configuracao["manifestacaoDeInteresse"] = "UMA_VEZ";
        using HttpResponseMessage resposta = await EnviarSegundaRetificacaoAsync(cliente, processo, configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        atual["manifestacaoDeInteresse"]!.GetValue<string>().Should().Be("UMA_VEZ");
        Fase(atual)["assinantes"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal(ContaA, ContaB);
    }

    private static async Task<HttpResponseMessage> EnviarSegundaRetificacaoAsync(HttpClient cliente, ProcessoComResultadosPreliminares processo, JsonObject configuracao)
    {
        JsonObject corpo = CorpoDa(await processo.NovoDocumentoAsync());
        corpo["numero"] = "001/2026-R2";
        corpo["configuracao"] = configuracao;
        return await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo.ProcessoId, corpo);
    }

    private async Task<ProcessoComResultadosPreliminares> ProcessoComAssinantesAsync(string nome)
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nome);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo.ProcessoId);
        Fase(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo.ProcessoId, await processo.NovoDocumentoAsync(), configuracao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        return processo;
    }

    [Fact]
    public async Task Retificar_SemPermissaoEmProcessoComAssinantes_NaoExibeAsContas()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComAssinantesAsync(nameof(Retificar_SemPermissaoEmProcessoComAssinantes_NaoExibeAsContas));
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost();
        using HttpClient cliente = host.CreateClient();
        using HttpRequestMessage pedido = await EnvioUnicoDaRetificacaoDeTeste.PedidoAsync(cliente, processo.ProcessoId, CorpoDa(await processo.NovoDocumentoAsync()));
        pedido.Headers.Remove(TestAuthHandler.RolesHeader);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.UserIdHeader, "conta_" + Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        corpo.Should().NotContain(ContaA).And.NotContain(ContaB).And.NotContain("assinantes");
    }

    [Fact]
    public async Task Retificar_FaseConcluidaSemItemPublicado_AceitaMudancaDosAssinantes()
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow;
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComOpcoesAsync(
            fixture, ProcessoComFaseDeEnsalamento(inicio), inicio.AddDays(12));
        await ExigirFaseConcluidaAsync(cenario);
        await using WebApplicationFactory<HostAssemblyMarker> host = CriarHost(cenario.Relogio);
        using HttpClient cliente = host.CreateClient();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, cenario.ProcessoId);
        FaseDeEnsalamento(configuracao)["assinantes"] = new JsonArray(ContaA, ContaB);
        await RetificarNaDataDoRelogioAsync(cliente, cenario, configuracao);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, cenario.ProcessoId);
        FaseDeEnsalamento(atual)["assinantes"]!.AsArray().Select(item => item!.GetValue<string>()).Should().Equal(ContaA, ContaB);
    }

    private static OpcoesDoProcessoSeletivoPublicavel ProcessoComFaseDeEnsalamento(DateTimeOffset inicio) => new()
    {
        Nome = $"Fase concluída {Guid.CreateVersion7()}",
        OrdemDaFaseDeResultado = 2,
        FasesAdicionais = [FaseDoCronogramaPublicavelDeTeste.Criar(
            FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("ENSALAMENTO"), 1, inicio, inicio.AddDays(10))],
    };

    private static JsonObject FaseDeEnsalamento(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(item => item!["chave"]!.GetValue<string>() == "fase_ensalamento")!.AsObject();

    private static async Task ExigirFaseConcluidaAsync(CenarioDaRetificacaoAtomica cenario)
    {
        JsonObject andamento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cenario.Cliente, cenario.ProcessoId);
        JsonNode fase = andamento["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == "fase_ensalamento")!;
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be("CONCLUIDA");
    }

    private static JsonObject Fase(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == ProcessoComResultadosPreliminares.ChaveDaFase)!.AsObject();

    private WebApplicationFactory<HostAssemblyMarker> CriarHost(TimeProvider? relogio = null)
    {
        Guid unidade = UnidadesDeTeste.Ceps.OrigemId;
        IAssinanteReader assinantes = Substitute.For<IAssinanteReader>();
        assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView(ContaA, "Pessoa fictícia A", unidade, true, true), new AssinanteView(ContaB, "Pessoa fictícia B", unidade, true, true)]);
        IUnidadeReader unidades = CriarLeitorDeUnidades(unidade);
        return fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicos =>
        {
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(assinantes));
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(unidades));
            if (relogio is not null) servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton(relogio));
        }));
    }

    private static IUnidadeReader CriarLeitorDeUnidades(Guid unidade)
    {
        IUnidadeReader unidades = Substitute.For<IUnidadeReader>();
        UnidadeView ceps = new(unidade, "CEPS", "CEPS", "ceps", "Unidade fictícia", null, "ADMINISTRATIVA", false, null);
        unidades.ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Contains("CEPS")), Arg.Any<CancellationToken>()).Returns([ceps]);
        unidades.ObterPorCodigoAsync("CEPS", Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        unidades.ObterPorIdSemCacheAsync(unidade, Arg.Any<CancellationToken>()).Returns(ceps);
        return unidades;
    }
}
