namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.FaseDoCronogramaPublicavelDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class IdaEVoltaDaConfiguracaoPublicadaEndpointTests(CascadingFixture fixture)
{
    // ADR-0104 ordena as versões; ADR-0177 vincula a vigência ao instante da retificação.
    private static readonly string[] CamposPropriosDeCadaPublicacao = ["versao", "publicadoEm"];

    [Fact]
    public async Task Retificar_ConfiguracaoExportadaSemMudanca_PreservaAConfiguracaoPublicada()
    {
        (Guid processoId, Guid documentoId) = await SemearAsync();
        using HttpClient client = fixture.Factory.CreateClient();
        using HttpResponseMessage publicacao = await PublicacaoPeloEndpointDeTeste.PublicarAsync(client, processoId, documentoId);
        publicacao.StatusCode.Should().Be(HttpStatusCode.NoContent, await publicacao.Content.ReadAsStringAsync());

        (JsonObject antes, string etag) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        ConferirConteudo(antes);

        await RetificarComConfiguracaoAsync(client, processoId, antes, etag);
        (JsonObject depois, _) = await EnvioUnicoDaRetificacaoDeTeste.LerAVersaoVigenteAsync(client, processoId);
        (await RetificacaoDeProcessoPublicadoDeTeste.VersoesAsync(fixture, processoId)).Should().Be(2);
        CompararConfiguracoes(antes, depois);
    }

    private async Task RetificarComConfiguracaoAsync(HttpClient client, Guid processoId, JsonObject configuracao, string etag)
    {
        Guid documentoId = await PublicacaoPeloEndpointDeTeste.SemearDocumentoConfirmadoAsync(fixture.Factory, processoId);
        JsonObject corpo = RetificacaoDeProcessoPublicadoDeTeste.CorpoDa(documentoId);
        corpo["configuracao"] = configuracao.DeepClone();
        using HttpRequestMessage pedido = EnvioUnicoDaRetificacaoDeTeste.PedidoCom(processoId, corpo, etag, Guid.CreateVersion7().ToString("N"));
        using HttpResponseMessage resposta = await client.SendAsync(pedido);
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static void CompararConfiguracoes(JsonObject antes, JsonObject depois)
    {
        antes.ToJsonString().Should().NotContain("andamento");
        depois.ToJsonString().Should().NotContain("andamento");
        antes["versao"]!.GetValue<int>().Should().Be(1);
        depois["versao"]!.GetValue<int>().Should().Be(2);
        ConferirInstantesDePublicacao(antes, depois);
        foreach (string campo in CamposPropriosDeCadaPublicacao)
        {
            antes.Remove(campo);
            depois.Remove(campo);
        }
        JsonNode.DeepEquals(antes, depois).Should().BeTrue($"a configuração exportada mudou: antes={antes}, depois={depois}");
    }

    private static void ConferirInstantesDePublicacao(JsonObject antes, JsonObject depois)
    {
        antes["publicadoEm"].Should().NotBeNull();
        depois["publicadoEm"].Should().NotBeNull();
        DateTimeOffset anterior = antes["publicadoEm"]!.GetValue<DateTimeOffset>();
        DateTimeOffset sucessor = depois["publicadoEm"]!.GetValue<DateTimeOffset>();
        anterior.Should().NotBe(default);
        sucessor.Should().BeAfter(anterior);
    }

    private async Task<(Guid ProcessoId, Guid DocumentoId)> SemearAsync()
    {
        FaseCronograma ancora = Criar("ENSALAMENTO", 2, 3);
        OpcoesDoProcessoSeletivoPublicavel opcoes = CriarOpcoes(ancora);
        await TiposDeAtoSeeder.SemearAsync(fixture.Factory.Services);
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext db = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        (ProcessoSeletivo processo, DocumentoAPublicar documento) = await ProcessoSeletivoPublicavelSeeder.SemearAsync(db, opcoes);
        return (processo.Id, documento.Id);
    }

    private static OpcoesDoProcessoSeletivoPublicavel CriarOpcoes(FaseCronograma ancora)
    {
        FaseCronograma inicio = Criar("CHAMADA", 3, 4);
        FaseCronograma fim = Criar("CLASSIFICACAO", 4, 5, noMesmoMomentoDaAnterior: true);
        inicio.DefinirReferenciaTemporalDosDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.InicioFase, null, ancora.Id).Value!);
        fim.DefinirReferenciaTemporalDosDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimFase, null, ancora.Id).Value!);
        return new()
        {
            Nome = $"Ida e volta {Guid.CreateVersion7()}",
            FasesAdicionais = [ancora, inicio, fim],
            Complementar = processo => DefinirFormularioDeBanca(processo, ancora.Id),
        };
    }

    private static void DefinirFormularioDeBanca(ProcessoSeletivo processo, Guid faseId)
    {
        DateTimeOffset inicio = new(2026, 3, 2, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset fim = new(2026, 3, 9, 0, 0, 0, TimeSpan.Zero);
        processo.DefinirFormularioSemConjuntoBasico("BANCA", faseId, false);
        processo.FormularioDoCodigo("BANCA")!.DeclararPrazoDeEnvio(new JanelaDeTempo(inicio, fim));
    }

    private static void ConferirConteudo(JsonObject antes)
    {
        DateTimeOffset prazoInicio = new(2026, 3, 2, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset prazoFim = new(2026, 3, 9, 0, 0, 0, TimeSpan.Zero);
        JsonArray fases = antes["cronograma"]!["fases"]!.AsArray();
        fases.Select(f => f!["tipoFaseCodigo"]!.GetValue<string>()).Should().Equal("RESULTADO_FINAL", "ENSALAMENTO", "CHAMADA", "CLASSIFICACAO");
        string chaveAncora = fases[1]!["chave"]!.GetValue<string>();
        ConferirReferencia(fases[2]!, "INICIO_FASE", chaveAncora);
        ConferirReferencia(fases[3]!, "FIM_FASE", chaveAncora);
        fases[3]!["noMesmoMomentoDaAnterior"]!.GetValue<bool>().Should().BeTrue();
        JsonNode formulario = antes["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "BANCA")!;
        formulario["inicioDoEnvio"]!.GetValue<DateTimeOffset>().Should().Be(prazoInicio);
        formulario["fimDoEnvio"]!.GetValue<DateTimeOffset>().Should().Be(prazoFim);
        formulario["faseChave"]!.GetValue<string>().Should().Be(chaveAncora);
    }

    private static void ConferirReferencia(JsonNode fase, string tipo, string chave)
    {
        JsonNode referencia = fase["referenciaTemporalDosDados"]!;
        referencia["tipo"]!.GetValue<string>().Should().Be(tipo);
        referencia["faseChave"]!.GetValue<string>().Should().Be(chave);
    }
}
