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
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class RetificacaoComCondicoesNasBancasIncluidasTests(CascadingFixture fixture)
{
    private const string Fase = "fase_nova_condicao";
    private const string Etapa = "etapa_nova_condicao";
    private const string Banca = "banca_nova_condicao";
    private const string TipoEtapa = "ETAPA_INCLUSAO_TESTE";
    private const string Modalidade = "AC";
    private const string DadoExistente = "DESEJA_NOME_SOCIAL";
    private const string DadoInexistente = "DADO_INEXISTENTE_TESTE";

    [Theory]
    [InlineData("fase")]
    [InlineData("etapa")]
    public async Task Retificar_ParteNovaComCondicaoDeDadoExistente_GravaBancaECondicao(string lugar)
    {
        bool bancaNaFase = lugar == "fase";
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_ParteNovaComCondicaoDeDadoExistente_GravaBancaECondicao));
        await SemearCatalogosAsync();
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        VersaoConfiguracao anterior = (await VersoesEmOrdemAsync(fixture, processo))[0];
        JsonObject alterado = original.DeepClone().AsObject();
        await PrepararParteNovaAsync(alterado, lugar);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
        await ConferirVersaoAnteriorAsync(cliente, processo, original, etag, anterior);
        await ConferirResultadoAsync(cliente, processo, bancaNaFase);
    }

    private async Task PrepararParteNovaAsync(JsonObject documento, string lugar)
    {
        bool bancaNaFase = lugar == "fase";
        AcrescentarPartes(documento, bancaNaFase, DadoExistente);
        DeclararModalidade(documento, bancaNaFase);
        await IncluirMotivoAsync(documento, bancaNaFase ? documento["cronograma"]!["fases"]!.AsArray()[^1]!.AsObject() : documento["etapas"]!.AsArray()[^1]!.AsObject(), bancaNaFase ? MotivoDoCadastroDeTeste.IncluirNaFase : MotivoDoCadastroDeTeste.IncluirNaEtapa);
        documento["motivosDeDecisao"]!.AsArray()[^1]!["justificativaDaInclusao"] = "Necessário para a nova configuração";
    }

    private async Task ConferirResultadoAsync(HttpClient cliente, Guid processo, bool bancaNaFase)
    {
        (JsonObject atual, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        atual["versao"]!.GetValue<int>().Should().Be(2);
        JsonNode parte = bancaNaFase ? atual["cronograma"]!["fases"]!.AsArray()[^1]! : atual["etapas"]!.AsArray()[^1]!;
        JsonNode banca = parte[bancaNaFase ? "bancasRequeridas" : "bancas"]![0]!;
        banca["chave"]!.GetValue<string>().Should().Be(Banca);
        ConferirItemExportado(banca);
        (await VersoesAsync(fixture, processo)).Should().Be(2);
        await ConferirBancoAsync(processo, bancaNaFase, banca["id"]!.GetValue<Guid>());
    }

    private static void ConferirItemExportado(JsonNode banca)
    {
        banca["modalidadesDaConvocacao"]!.AsArray().Select(codigo => codigo!.GetValue<string>()).Should().Equal(Modalidade);
        JsonNode item = banca["itensDeConferencia"]![0]!;
        item["chave"]!.GetValue<string>().Should().Be("verificacao");
        item["texto"]!.GetValue<string>().Should().Be("Verificar condição.");
        JsonNode condicao = item["condicoes"]![0]![0]!;
        condicao["codigoDoDado"]!.GetValue<string>().Should().Be(DadoExistente);
        condicao["operador"]!.GetValue<string>().Should().Be("IGUAL");
        condicao["valor"]!.GetValue<bool>().Should().BeTrue();
    }

    [Theory]
    [InlineData("fase")]
    [InlineData("etapa")]
    public async Task Retificar_ParteNovaComCondicaoDeDadoInexistente_RecusaSemCriarVersao(string lugar)
    {
        bool bancaNaFase = lugar == "fase";
        (HttpClient cliente, Guid processo, Guid documento) = await PublicadoAsync(fixture, nameof(Retificar_ParteNovaComCondicaoDeDadoInexistente_RecusaSemCriarVersao));
        await SemearCatalogosAsync();
        (JsonObject original, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonObject alterado = original.DeepClone().AsObject();
        int posicao = bancaNaFase ? alterado["cronograma"]!["fases"]!.AsArray().Count : alterado["etapas"]!.AsArray().Count;
        AcrescentarPartes(alterado, bancaNaFase, DadoInexistente);
        await IncluirMotivoAsync(alterado, bancaNaFase ? alterado["cronograma"]!["fases"]!.AsArray()[^1]!.AsObject() : alterado["etapas"]!.AsArray()[^1]!.AsObject(), bancaNaFase ? MotivoDoCadastroDeTeste.IncluirNaFase : MotivoDoCadastroDeTeste.IncluirNaEtapa);
        using HttpResponseMessage resposta = await EnviarComAConfiguracaoAsync(cliente, processo, documento, alterado);
        await ConferirRecusaAsync(cliente, processo, original, etag, resposta, bancaNaFase, posicao);
    }

    private async Task ConferirRecusaAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, HttpResponseMessage resposta, bool bancaNaFase, int posicao)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        using JsonDocument problema = JsonDocument.Parse(corpo);
        string parte = bancaNaFase ? $"/cronograma/fases/{posicao}/bancasRequeridas" : $"/etapas/{posicao}/bancas";
        string ponteiro = $"{parte}/0/itensDeConferencia/0/condicoes/0/0/codigoDoDado";
        problema.RootElement.GetProperty("errors").EnumerateArray().Should().Contain(erro =>
            erro.GetProperty("code").GetString() == "uniplus.predicado_dnf.dado_desconhecido"
            && erro.GetProperty("field").GetString() == ponteiro, corpo);
        (await VersoesAsync(fixture, processo)).Should().Be(1);
        (JsonObject atual, string etagAtual) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(cliente, processo);
        JsonNode.DeepEquals(original, atual).Should().BeTrue();
        etagAtual.Should().Be(etag);
    }

    private async Task SemearCatalogosAsync()
    {
        await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, Guid.CreateVersion7().ToString("N")[^8..]);
        await TiposDeEtapaSeeder.SemearAsync(fixture.Factory.Services, TipoEtapa);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        if ((await banco.TiposFase.ToListAsync()).Exists(tipo => tipo.Codigo.Valor == "MATRICULA")) return;
        Result<TipoFase> fase = TipoFase.Criar("MATRICULA", "Matrícula", null, baseLegal: null, origemData: "NO_EDITAL",
            sinalizadores: new SinalizadoresInformados(true, false, false, false, false));
        fase.IsSuccess.Should().BeTrue(fase.Error?.Message);
        banco.TiposFase.Add(fase.Value!);
        await banco.SaveChangesAsync();
    }

    private async Task IncluirMotivoAsync(JsonObject documento, JsonObject lugar, Action<JsonObject, JsonObject, string> incluir)
    {
        string codigo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        incluir(documento, lugar, codigo);
    }

    private static void AcrescentarPartes(JsonObject documento, bool bancaNaFase, string dado)
    {
        DateTimeOffset inicio = DateTimeOffset.UtcNow.AddDays(30);
        JsonObject fase = new()
        {
            ["chave"] = Fase,
            ["tipoFaseCodigo"] = "MATRICULA",
            ["unidadeResponsavelCodigo"] = "CEPS",
            ["inicio"] = Formatar(inicio),
            ["fim"] = Formatar(inicio.AddDays(5)),
        };
        if (bancaNaFase) fase["bancasRequeridas"] = new JsonArray(CriarBanca(dado));
        documento["cronograma"]!["fases"]!.AsArray().Add(fase);
        AcrescentarEtapa(documento, bancaNaFase, dado);
    }

    private static void DeclararModalidade(JsonObject documento, bool bancaNaFase)
    {
        JsonNode parte = bancaNaFase ? documento["cronograma"]!["fases"]!.AsArray()[^1]! : documento["etapas"]!.AsArray()[^1]!;
        parte[bancaNaFase ? "bancasRequeridas" : "bancas"]![0]!["modalidadesDaConvocacao"] = new JsonArray(Modalidade);
    }

    private static void AcrescentarEtapa(JsonObject documento, bool bancaNaFase, string dado)
    {
        JsonObject etapa = documento["etapas"]![0]!.DeepClone().AsObject();
        etapa.Remove("id");
        etapa["chave"] = Etapa;
        etapa["nome"] = "Avaliação adicional";
        etapa["tipoEtapaCodigo"] = TipoEtapa;
        etapa["faseChave"] = Fase;
        etapa["bancas"] = bancaNaFase ? new JsonArray() : new JsonArray(CriarBanca(dado));
        documento["etapas"]!.AsArray().Add(etapa);
    }

    private static JsonObject CriarBanca(string dado) => new()
    {
        ["chave"] = Banca,
        ["tipoBancaCodigo"] = "BANCA_ANALISE_DOCUMENTAL",
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
        ["itensDeConferencia"] = new JsonArray(CriarItem(dado)),
    };

    private static JsonObject CriarItem(string dado) => new()
    {
        ["chave"] = "verificacao",
        ["texto"] = "Verificar condição.",
        ["condicoes"] = new JsonArray(new JsonArray(new JsonObject
        {
            ["codigoDoDado"] = dado,
            ["operador"] = "IGUAL",
            ["valor"] = true,
        })),
    };

    private static string Formatar(DateTimeOffset instante) => instante.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture);

    private async Task ConferirBancoAsync(Guid processo, bool bancaNaFase, Guid bancaId)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        List<IdentidadeDaBanca> identidades = await banco.Set<IdentidadeDaBanca>().AsNoTracking()
            .Include(banca => banca.ModalidadesDaConvocacao)
            .Include(banca => banca.ItensDeConferencia).ThenInclude(item => item.Condicoes)
            .Where(banca => banca.ProcessoSeletivoId == processo).ToListAsync();
        IdentidadeDaBanca identidade = identidades.Single(banca => banca.Chave.Valor == Banca);
        identidade.Id.Should().Be(bancaId);
        await ConferirVinculoDaBancaAsync(banco, bancaNaFase, bancaId);
        identidade.FiltroDeModalidadesDeclarado.Should().BeTrue();
        identidade.ModalidadesDaConvocacao.Select(modalidade => modalidade.Codigo).Should().Equal(Modalidade);
        ConferirItemGravado(identidade);
    }

    private static async Task ConferirVinculoDaBancaAsync(UniPlusDbContext banco, bool bancaNaFase, Guid bancaId)
    {
        bool bancaGravada = bancaNaFase
            ? await banco.Set<BancaRequerida>().AnyAsync(banca => banca.Id == bancaId)
            : await banco.Set<BancaDaEtapa>().AnyAsync(banca => banca.Id == bancaId);
        bancaGravada.Should().BeTrue();
    }

    private static void ConferirItemGravado(IdentidadeDaBanca identidade)
    {
        ItemDeConferencia item = identidade.ItensDeConferencia.Should().ContainSingle().Subject;
        item.Chave.Valor.Should().Be("verificacao");
        item.Texto.Should().Be("Verificar condição.");
        ComparacaoDoItemDeConferencia condicao = item.Condicoes.Should().ContainSingle().Subject;
        condicao.CodigoDoDado.Should().Be(DadoExistente);
        condicao.Operador.Should().Be(Operador.Igual);
        condicao.ValorBooleano.Should().BeTrue();
    }

    private async Task ConferirVersaoAnteriorAsync(HttpClient cliente, Guid processo, JsonObject original, string etag, VersaoConfiguracao anterior)
    {
        (JsonObject antiga, string etagAntiga) = await ExportarPrimeiraAsync(cliente, processo);
        JsonNode.DeepEquals(original, antiga).Should().BeTrue();
        etagAntiga.Should().Be(etag);
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(fixture, processo);
        versoes.Should().HaveCount(2);
        versoes[0].NumeroVersao.Should().Be(1);
        versoes[0].Id.Should().Be(anterior.Id);
        versoes[0].HashConfiguracao.Should().Be(anterior.HashConfiguracao);
        versoes[0].ConfiguracaoCongeladaCanonica.Should().Equal(anterior.ConfiguracaoCongeladaCanonica);
    }

    private static async Task<(JsonObject, string)> ExportarPrimeiraAsync(HttpClient cliente, Guid processo)
    {
        using HttpRequestMessage pedido = new(HttpMethod.Get, new Uri($"/api/selecao/processos-seletivos/{processo}/configuracao?versao=1", UriKind.Relative));
        pedido.Headers.Authorization = new AuthenticationHeaderValue(TestAuthHandler.AuthorizationScheme, TestAuthHandler.TokenValue);
        pedido.Headers.TryAddWithoutValidation(TestAuthHandler.RolesHeader, "plataforma-admin");
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.uniplus.configuracao-de-processo-seletivo.v1+json"));
        using HttpResponseMessage resposta = await cliente.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (JsonNode.Parse(await resposta.Content.ReadAsStringAsync())!.AsObject(), resposta.Headers.ETag!.Tag);
    }
}
