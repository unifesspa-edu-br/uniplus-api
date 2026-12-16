namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComRetiradaDeBancaTests(CascadingFixture fixture)
{
    private const string Fase = "fase_futura_retirada";
    private const string BancaMantida = "banca_mantida";
    private const string BancaRetirada = "banca_retirada";
    private const string TipoBanca = "BANCA_ANALISE_DOCUMENTAL";

    [Fact]
    public async Task Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar()
    {
        (HttpClient cliente, Guid processo, JsonObject vigente) = await PublicarComDuasBancasAsync(nameof(Retificar_RetiradaDeBancaComDesignacaoDePessoa_RecusaSemGravar));
        Guid banca = ConferirBancasDaFase(vigente, BancaMantida, BancaRetirada)[1];
        await DesignarPessoaAsync(processo, banca);
        JsonObject alterada = SemBancaRetirada(vigente);
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, "uniplus.selecao.retificacao.banca_com_designacao_nao_sai");
    }

    [Fact]
    public async Task Retificar_RetiradaDeBancaEmFaseIniciada_Recusa()
    {
        DateTimeOffset agora = DateTimeOffset.UtcNow;
        await using CenarioDaRetificacaoAtomica cenario = await CenarioDaRetificacaoAtomica.PublicadoComInscricaoAsync(
            fixture, nameof(Retificar_RetiradaDeBancaEmFaseIniciada_Recusa), agora, agora.AddDays(10));
        await SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        AcrescentarFaseComDuasBancas(configuracao);
        await RetificarAsync(cenario.Cliente, cenario.ProcessoId, await cenario.SemearDocumentoAsync(), configuracao, "001/2026-R1");
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cenario.Cliente, cenario.ProcessoId);
        cenario.Relogio!.Advance(TimeSpan.FromDays(31));
        await ConferirFaseEmAndamentoAsync(cenario.Cliente, cenario.ProcessoId);
        await ConferirRecusaSemGravacaoAsync(cenario.Cliente, cenario.ProcessoId, SemBancaRetirada(vigente),
            "uniplus.selecao.retificacao.fase_em_andamento_alterada", DateOnly.FromDateTime(cenario.Relogio.GetUtcNow().UtcDateTime));
    }

    private static async Task ConferirFaseEmAndamentoAsync(HttpClient cliente, Guid processo)
    {
        JsonObject andamento = await ConsultaDoAndamentoDeTeste.ConsultarAsync(cliente, processo);
        JsonNode fase = andamento["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == Fase)!;
        fase["andamento"]!["codigo"]!.GetValue<string>().Should().Be("EM_ANDAMENTO");
    }

    [Fact]
    public async Task Retificar_BancaNovaComChaveDeBancaRetirada_Recusa()
    {
        (HttpClient cliente, Guid processo, JsonObject vigente) = await PublicarComDuasBancasAsync(nameof(Retificar_BancaNovaComChaveDeBancaRetirada_Recusa));
        await RetirarBancaAsync(cliente, processo, vigente);
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        JsonObject alterada = atual.DeepClone().AsObject();
        BancasDaFase(alterada).Add(NovaBanca(BancaRetirada));
        await ConferirRecusaSemGravacaoAsync(cliente, processo, alterada, "uniplus.selecao.documento_da_configuracao.chave_repetida");
    }

    private async Task<(HttpClient, Guid, JsonObject)> PublicarComDuasBancasAsync(string nome)
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nome);
        await SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        AcrescentarFaseComDuasBancas(configuracao);
        await RetificarAsync(cliente, processo, documento, configuracao, "001/2026-R1");
        (JsonObject vigente, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        vigente["versao"]!.GetValue<int>().Should().Be(2);
        return (cliente, processo, vigente);
    }

    private async Task DesignarPessoaAsync(Guid processo, Guid banca)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        Guid versao = (await VersoesEmOrdemAsync(fixture, processo))[^1].Id;
        PessoaDaBanca pessoa = new(Guid.CreateVersion7().ToString(), Guid.CreateVersion7().ToString());
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-1);
        PortariaDeDesignacao portaria = PortariaDeDesignacao.Criar(processo, "1").Value!;
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(banca, pessoa, TitularidadeNaBanca.Titular, FuncaoNaBanca.Presidencia, inicio, inicio.AddDays(10));
        designacao.Designar(portaria.Id, versao, pessoa, inicio.AddDays(-1));
        contexto.AddRange(portaria, designacao);
        await contexto.SaveChangesAsync();
    }

    private static JsonObject SemBancaRetirada(JsonObject vigente)
    {
        JsonObject alterada = vigente.DeepClone().AsObject();
        JsonArray bancas = BancasDaFase(alterada);
        bancas.Remove(bancas.Single(banca => banca!["chave"]!.GetValue<string>() == BancaRetirada));
        return alterada;
    }

    private async Task ConferirRecusaSemGravacaoAsync(HttpClient cliente, Guid processo, JsonObject alterada, string codigo, DateOnly? dataDoAto = null)
    {
        (JsonObject vigente, string hash) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        List<IdentidadeDaBanca> bancas = await LerTodasAsBancasAsync(processo);
        int atos = await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterada, dataDoAto);
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        JsonNode.Parse(corpo)!["errors"]!.AsArray().Select(erro => erro!["code"]!.GetValue<string>()).Should().Contain(codigo);
        await ConferirEstadoAposRecusaAsync(cliente, processo, vigente, hash, versoes, bancas, atos);
    }

    private async Task ConferirEstadoAposRecusaAsync(HttpClient cliente, Guid processo, JsonObject vigente, string hash,
        List<VersaoConfiguracao> versoes, List<IdentidadeDaBanca> bancas, int atos)
    {
        (JsonObject atual, string hashAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(atual, vigente).Should().BeTrue();
        hashAtual.Should().Be(hash);
        (await VersoesEmOrdemAsync(fixture, processo)).Select(versao => (versao.Id, versao.HashConfiguracao))
            .Should().Equal(versoes.Select(versao => (versao.Id, versao.HashConfiguracao)));
        (await LerTodasAsBancasAsync(processo)).Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao))
            .Should().BeEquivalentTo(bancas.Select(banca => (banca.Id, banca.Chave.Valor, banca.RetiradaNaVersao)));
        (await EstadoDaRetificacaoNoBanco.AtosDoProcessoAsync(fixture.Factory.Services, processo)).Should().Be(atos);
    }

    private async Task<List<IdentidadeDaBanca>> LerTodasAsBancasAsync(Guid processo)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await contexto.Set<IdentidadeDaBanca>().AsNoTracking().Where(banca => banca.ProcessoSeletivoId == processo).ToListAsync();
    }

    [Fact]
    public async Task Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada()
    {
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_RetiradaDeUmaDasBancasDaFaseNaoIniciada_GravaNovaVersaoMarcandoARetirada));
        await SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        AcrescentarFaseComDuasBancas(configuracao);
        await RetificarAsync(cliente, processo, documento, configuracao, "001/2026-R1");
        (JsonObject versaoDois, string hash) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        versaoDois["versao"]!.GetValue<int>().Should().Be(2);
        Guid[] bancas = ConferirBancasDaFase(versaoDois, BancaMantida, BancaRetirada);
        List<IdentidadeDaBanca> antes = await LerBancasAsync(processo, bancas);
        string hashNoBanco = (await VersoesEmOrdemAsync(fixture, processo))[1].HashConfiguracao;
        await RetirarBancaAsync(cliente, processo, versaoDois);
        await ConferirRetiradaAsync(cliente, processo, versaoDois, hash, hashNoBanco, bancas, antes);
    }

    private async Task SemearCatalogosAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await contexto.TiposFase.ToListAsync()).Exists(tipo => tipo.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> fase = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        fase.IsSuccess.Should().BeTrue(fase.Error?.Message);
        contexto.TiposFase.Add(fase.Value!);
        await contexto.SaveChangesAsync();
    }

    private static void AcrescentarFaseComDuasBancas(JsonObject configuracao)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        configuracao["cronograma"]!["fases"]!.AsArray().Add(new JsonObject
        {
            ["chave"] = Fase,
            ["tipoFaseCodigo"] = "MATRICULA",
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = Formatar(inicio),
            ["fim"] = Formatar(inicio.AddDays(5)),
            ["bancasRequeridas"] = new JsonArray(NovaBanca(BancaMantida), NovaBanca(BancaRetirada)),
        });
    }

    private static JsonObject NovaBanca(string chave) => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = TipoBanca,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
    };

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    private static async Task RetificarAsync(HttpClient cliente, Guid processo, Guid documento, JsonObject configuracao, string numero)
    {
        JsonObject corpo = CorpoDa(documento);
        corpo["numero"] = numero;
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private async Task RetirarBancaAsync(HttpClient cliente, Guid processo, JsonObject versaoDois)
    {
        JsonObject configuracao = versaoDois.DeepClone().AsObject();
        JsonArray bancas = BancasDaFase(configuracao);
        bancas.Remove(bancas.Single(b => b!["chave"]!.GetValue<string>() == BancaRetirada));
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        await RetificarAsync(cliente, processo, documento, configuracao, "001/2026-R2");
    }

    private async Task ConferirRetiradaAsync(HttpClient cliente, Guid processo, JsonObject versaoDois, string hash, string hashNoBanco, Guid[] bancas, List<IdentidadeDaBanca> antes)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(3);
        ConferirBancasDaFase(atual, BancaMantida).Should().Equal(bancas[0]);
        (JsonObject antiga, string hashAntigo) = await ExportarVersaoDoisAsync(cliente, processo);
        JsonNode.DeepEquals(antiga, versaoDois).Should().BeTrue();
        hashAntigo.Should().Be(hash);
        ConferirBancasDaFase(antiga, BancaMantida, BancaRetirada).Should().Equal(bancas);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(3);
        versoes[1].HashConfiguracao.Should().Be(hashNoBanco);
        ConferirBancasNoBanco(antes, await LerBancasAsync(processo, bancas));
    }

    private static Guid[] ConferirBancasDaFase(JsonObject configuracao, params string[] chaves)
    {
        JsonArray bancas = BancasDaFase(configuracao);
        bancas.Select(b => b!["chave"]!.GetValue<string>()).Should().BeEquivalentTo(chaves);
        return [.. chaves.Select(chave => bancas.Single(b => b!["chave"]!.GetValue<string>() == chave)!["id"]!.GetValue<Guid>())];
    }

    private static JsonArray BancasDaFase(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == Fase)!["bancasRequeridas"]!.AsArray();

    private async Task<List<IdentidadeDaBanca>> LerBancasAsync(Guid processo, Guid[] bancas)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext contexto = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        return await contexto.Set<IdentidadeDaBanca>().AsNoTracking()
            .Where(banca => banca.ProcessoSeletivoId == processo && bancas.Contains(banca.Id)).ToListAsync();
    }

    private static void ConferirBancasNoBanco(List<IdentidadeDaBanca> antes, List<IdentidadeDaBanca> depois)
    {
        antes.Should().HaveCount(2);
        antes.Should().OnlyContain(banca => banca.RetiradaNaVersao == null);
        depois.Should().HaveCount(antes.Count);
        depois.Select(banca => banca.Id).Should().BeEquivalentTo(antes.Select(banca => banca.Id));
        depois.Single(banca => banca.Chave.Valor == BancaMantida).RetiradaNaVersao.Should().BeNull();
        depois.Single(banca => banca.Chave.Valor == BancaRetirada).RetiradaNaVersao.Should().Be(3);
    }

    private static async Task<(JsonObject, string)> ExportarVersaoDoisAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao?versao=2", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }
}
