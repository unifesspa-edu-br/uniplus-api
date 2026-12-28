namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

internal sealed class CenarioDeProcessoComDuasBancas(CascadingFixture fixture)
{
    internal const string Fase = "fase_futura_retirada";
    internal const string BancaMantida = "banca_mantida";
    internal const string BancaRetirada = "banca_retirada";
    internal const string TipoBanca = "BANCA_ANALISE_DOCUMENTAL";

    internal static OpcoesDoProcessoSeletivoPublicavel ProcessoComAnteriorConcluivel(string nome, DateTimeOffset agora) => new()
    {
        Nome = nome,
        InicioDaFaseDeResultado = agora.AddDays(-1),
        FimDasInscricoes = agora.AddDays(10),
        ProdutosDaFase = PublicarProdutoDoEditalEndpointTests.ProdutosDaHomologacao(),
    };

    internal async Task<(HttpClient Cliente, Guid ProcessoId, Guid FaseId, Guid BancaMantidaId, Guid BancaRetiradaId, JsonObject Vigente, string Hash)> PublicarComDuasBancasAsync(string nome, HttpClient? cliente = null, string tipoBancaRetirada = TipoBanca)
    {
        (HttpClient clienteDaPublicacao, Guid processo, Guid documento) = await PublicarAsync(nome, cliente);
        await SemearCatalogosAsync();
        (JsonObject configuracao, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(clienteDaPublicacao, processo);
        await AcrescentarFaseComDuasBancasAsync(configuracao, tipoBancaRetirada);
        await RetificarAsync(clienteDaPublicacao, processo, documento, configuracao, "001/2026-R1");
        (JsonObject vigente, string hash) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(clienteDaPublicacao, processo);
        vigente["versao"]!.GetValue<int>().Should().Be(2);
        JsonNode fase = vigente["cronograma"]!["fases"]!.AsArray().Single(item => item!["chave"]!.GetValue<string>() == Fase)!;
        JsonArray bancas = BancasDaFase(vigente);
        Guid mantida = bancas.Single(banca => banca!["chave"]!.GetValue<string>() == BancaMantida)!["id"]!.GetValue<Guid>();
        Guid retirada = bancas.Single(banca => banca!["chave"]!.GetValue<string>() == BancaRetirada)!["id"]!.GetValue<Guid>();
        return (clienteDaPublicacao, processo, fase["id"]!.GetValue<Guid>(), mantida, retirada, vigente, hash);
    }

    private async Task<(HttpClient, Guid, Guid)> PublicarAsync(string nome, HttpClient? cliente)
    {
        if (cliente is null) return await PublicadoAsync(fixture, nome);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        (Guid processo, Guid abertura) = await PublicacaoPeloEndpointDeTeste.SemearProcessoAsync(fixture.Factory, nome);
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(cliente, processo, abertura);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        return (cliente, processo, documento);
    }

    internal async Task DesignarPessoaAsync(Guid processo, Guid banca)
    {
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
        {
            Guid versao = (await VersoesEmOrdemAsync(fixture, processo))[^1].Id;
            PessoaDaBanca pessoa = new(Guid.CreateVersion7().ToString(), Guid.CreateVersion7().ToString());
            DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(-1);
            PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(contexto, processo, "1", banca);
            await PortariasNoBancoDeTeste.IncluirAsync(contexto, portaria.Id, pessoa);
            DesignacaoNaBanca designacao = CenarioDeDesignacaoEmBanca.NovaDesignacao(banca, FuncaoNaBanca.Presidencia, pessoa, inicio, inicio.AddDays(10));
            designacao.Designar(portaria.Id, versao, pessoa, inicio.AddDays(-1));
            contexto.Add(designacao);
            await contexto.SaveChangesAsync();
        });
    }

    internal async Task RegistrarDecisaoAsync(Guid processo, Guid banca)
    {
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
        {
            Guid versao = (await VersoesEmOrdemAsync(fixture, processo))[^1].Id;
            await ApoioDaDecisaoDaHomologacao.RegistrarAsync(contexto, processo, versao, banca, DateTimeOffset.UtcNow);
        });
    }

    internal static JsonObject SemBancaRetirada(JsonObject vigente)
    {
        JsonObject alterada = vigente.DeepClone().AsObject();
        JsonArray bancas = BancasDaFase(alterada);
        bancas.Remove(bancas.Single(banca => banca!["chave"]!.GetValue<string>() == BancaRetirada));
        return alterada;
    }

    internal async Task SemearCatalogosAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        await EstadoDaRetificacaoNoBanco.ConsultarAsync(fixture.Factory.Services, async contexto =>
        {
            if ((await contexto.TiposFase.ToListAsync()).Exists(tipo => tipo.Codigo.Valor == "MATRICULA")) return;
            Result<TipoFase> fase = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
                sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
            fase.IsSuccess.Should().BeTrue(fase.Error?.Message);
            contexto.TiposFase.Add(fase.Value!);
            await contexto.SaveChangesAsync();
        });
    }

    internal async Task AcrescentarFaseComDuasBancasAsync(JsonObject configuracao, string tipoBancaRetirada = TipoBanca)
    {
        JsonObject fase = NovaFaseComDuasBancas(tipoBancaRetirada);
        configuracao["cronograma"]!["fases"]!.AsArray().Add(fase);
        MotivoDoCadastroDeTeste.IncluirNaFaseDeProcessoPublicado(configuracao, fase, await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services));
    }

    internal async Task ConcluirFaseAnteriorAsync(CenarioDaRetificacaoAtomica cenario)
    {
        FakeTimeProvider relogio = cenario.Relogio ?? throw new InvalidOperationException("O cenário exige um relógio controlado.");
        relogio.Advance(TimeSpan.FromDays(11));
        PublicarProdutoDoEditalEndpointTests.ItensDoTeste itens =
            await PublicarProdutoDoEditalEndpointTests.ConsultarPreliminarEDefinitivoAsync(cenario.Cliente, cenario.ProcessoId);
        DateTimeOffset depoisDosResultados = relogio.GetUtcNow() + TimeSpan.FromDays(20);
        await PublicarProdutoAsync(cenario, itens.Preliminar, relogio.GetUtcNow());
        await PrazosDeRecursoNoBanco.AvancarAteOFimAsync(relogio, cenario.Servicos, cenario.ProcessoId);
        await PublicarProdutoAsync(cenario, itens.Definitivo, relogio.GetUtcNow());
        relogio.SetUtcNow(depoisDosResultados);
    }

    private async Task PublicarProdutoAsync(CenarioDaRetificacaoAtomica cenario, Guid item, DateTimeOffset instante)
    {
        Guid documento = await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(fixture.Factory, cenario.ProcessoId, TiposDeMidiaDeArquivo.Pdf, "lista.pdf");
        var opcoes = new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao { DataDoAto = instante.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) };
        using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(cenario.Cliente, cenario.ProcessoId, item, documento, opcoes);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static JsonObject NovaFaseComDuasBancas(string tipoBancaRetirada)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        return new JsonObject
        {
            ["chave"] = Fase,
            ["tipoFaseCodigo"] = "MATRICULA",
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = Formatar(inicio),
            ["fim"] = Formatar(inicio.AddDays(5)),
            ["bancasRequeridas"] = new JsonArray(NovaBanca(BancaMantida), NovaBanca(BancaRetirada, tipoBancaRetirada)),
        };
    }

    internal static JsonObject NovaBanca(string chave, string tipoBanca = TipoBanca) => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = tipoBanca,
        ["modalidadesDaConvocacao"] = new JsonArray("AC"),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
    };

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    internal static async Task RetificarAsync(HttpClient cliente, Guid processo, Guid documento, JsonObject configuracao, string numero)
    {
        JsonObject corpo = CorpoDa(documento);
        corpo["numero"] = numero;
        corpo["configuracao"] = configuracao;
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.EnviarAsync(cliente, processo, corpo);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    internal async Task RetirarBancaAsync(HttpClient cliente, Guid processo, JsonObject versaoDois)
    {
        JsonObject configuracao = SemBancaRetirada(versaoDois);
        Guid documento = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processo);
        await RetificarAsync(cliente, processo, documento, configuracao, "001/2026-R2");
    }

    internal static Guid[] ConferirBancasDaFase(JsonObject configuracao, params string[] chaves)
    {
        JsonArray bancas = BancasDaFase(configuracao);
        bancas.Select(b => b!["chave"]!.GetValue<string>()).Should().BeEquivalentTo(chaves);
        return [.. chaves.Select(chave => bancas.Single(b => b!["chave"]!.GetValue<string>() == chave)!["id"]!.GetValue<Guid>())];
    }

    internal static JsonArray BancasDaFase(JsonObject configuracao) => configuracao["cronograma"]!["fases"]!.AsArray()
        .Single(fase => fase!["chave"]!.GetValue<string>() == Fase)!["bancasRequeridas"]!.AsArray();

    internal static async Task<(JsonObject, string)> ExportarVersaoDoisAsync(HttpClient cliente, Guid processo)
    {
        using HttpResponseMessage resposta = await EnvioUnicoDaRetificacaoDeTeste.ExportarAsync(cliente, processo, 2);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }
}
