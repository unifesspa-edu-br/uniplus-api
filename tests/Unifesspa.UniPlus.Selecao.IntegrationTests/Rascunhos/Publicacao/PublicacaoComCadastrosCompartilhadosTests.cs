namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaPublicacaoDoRascunho;

[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PublicacaoComCadastrosCompartilhadosTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "diogo.souza";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);

    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();

    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact(DisplayName = "Publicar ofertas com as mesmas regras e bancas do mesmo tipo conserva as referências em cada oferta e banca")]
    public async Task Publicar_OfertasComMesmasRegrasEBancasDoMesmoTipo_ConservaCadaReferencia()
    {
        string sufixo = Guid.CreateVersion7().ToString("N")[^8..];
        CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos = await CatalogosDoEnvelopeFechado.SemearCatalogosRicosAsync(fixture.Factory, sufixo);
        string outraOferta = await OfertaDoCadastroDeTeste.SemearAsync(fixture.Factory.Services, UnidadesDeTeste.Ceps.OrigemId);
        string motivo = await MotivoDoCadastroDeTeste.SemearAsync(fixture.Factory.Services);
        RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta,
            documento => { PrepararDocumento(documento, sufixo, outraOferta, catalogos.ModalidadeIdPorCodigo.Keys); MotivoDoCadastroDeTeste.IncluirNaEtapa(documento, documento["etapas"]![0]!.AsObject(), motivo); });
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        await ConferirReferenciasAsync(rascunho.Id, catalogos);
    }

    private static void PrepararDocumento(JsonObject documento, string sufixo, string outraOferta, IEnumerable<string> modalidades)
    {
        JsonObject primeira = DistribuicaoFederal(CatalogosDoEnvelopeFechado.CodigoDaOferta(sufixo), sufixo, modalidades);
        JsonObject segunda = primeira.DeepClone().AsObject();
        segunda["ofertaCursoCodigo"] = outraOferta;
        documento["distribuicaoVagas"] = new JsonArray(primeira, segunda);
        documento["preenchimentoDasVagas"] = PreenchimentoFederal();
        documento["etapas"]![0]!["bancas"] = new JsonArray(Banca("banca_1"), Banca("banca_2"));
        documento["etapas"]![0]!["condicaoDoPublico"] = new JsonArray([.. modalidades.Select(static codigo =>
            (JsonNode)new JsonArray(new JsonObject { ["codigoDoDado"] = "MODALIDADE_CONVOCACAO", ["operador"] = "IGUAL", ["valor"] = codigo }))]);
        foreach (JsonNode? banca in documento["cronograma"]!["fases"]![0]!["bancasRequeridas"]!.AsArray())
            banca!["modalidadesDaConvocacao"] = new JsonArray([.. modalidades.Select(static codigo => (JsonNode?)JsonValue.Create(codigo))]);
        AcrescentarDadosDaReserva(documento);
    }

    private static void AcrescentarDadosDaReserva(JsonObject documento)
    {
        string[] dados = ["CONCORRER_EP", "PCD", "CONCORRER_PCD", "INDIGENA", "QUILOMBOLA", "CONCORRER_PPI", "CONCORRER_Q", "CONCORRER_RENDA", "BAIXA_RENDA"];
        JsonArray itens = documento["formularios"]![0]!["itens"]!.AsArray();
        int proximaOrdem = itens.Max(item => item!["ordem"]!.GetValue<int>()) + 1;
        foreach ((string dado, int ordem) in dados.Select((dado, ordem) => (dado, ordem)))
        {
            itens.Add(ItemDaReserva(dado, proximaOrdem + ordem));
        }

        documento.ObterOuCriarObjeto("coleta")["calculosDosDados"] = JsonNode.Parse("""
            [{"codigoDoDado":"EGRESSO_ESCOLA_PUBLICA","regras":[{"quando":[[{"codigoDoDado":"COR_RACA","operador":"IGUAL","valor":"PRETA"}]]}]}]
            """);
    }

    private static JsonObject ItemDaReserva(string dado, int ordem) => new()
    {
        ["codigoDoDado"] = dado,
        ["paginaCodigo"] = "DADOS",
        ["ordem"] = ordem,
        ["rotulo"] = dado,
        ["obrigatoriedade"] = new JsonObject { ["tipo"] = "SEMPRE" },
    };

    private static JsonObject PreenchimentoFederal() => JsonNode.Parse("""
        {"regraDeOcupacao":{"codigo":"OCUPACAO_LEI_12711","versao":"v1"},"ordemDeOcupacao":["AC","LI_EP","LI_PCD","LI_Q","LI_PPI","LB_EP","LB_PCD","LB_Q","LB_PPI"],
         "regraDoMomentoDoRemanejamento":{"codigo":"REMANEJAMENTO_NA_HORA","versao":"v1"},
         "regraDoQuadroDeRemanejamento":{"codigo":"QUADRO_REMANEJAMENTO_LEI_12711","versao":"v1"},"quadroDeRemanejamento":[
          {"modalidadeCodigo":"AC"},
          {"modalidadeCodigo":"LI_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","AC"]},
          {"modalidadeCodigo":"LI_PCD","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_EP","AC"]},
          {"modalidadeCodigo":"LI_Q","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_PPI","LI_PCD","LI_EP","AC"]},
          {"modalidadeCodigo":"LI_PPI","destinos":["LB_PPI","LB_Q","LB_PCD","LB_EP","LI_Q","LI_PCD","LI_EP","AC"]},
          {"modalidadeCodigo":"LB_EP","destinos":["LB_PPI","LB_Q","LB_PCD","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},
          {"modalidadeCodigo":"LB_PCD","destinos":["LB_PPI","LB_Q","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},
          {"modalidadeCodigo":"LB_Q","destinos":["LB_PPI","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]},
          {"modalidadeCodigo":"LB_PPI","destinos":["LB_Q","LB_PCD","LB_EP","LI_PPI","LI_Q","LI_PCD","LI_EP","AC"]}
         ]}
        """)!.AsObject();

    private static JsonObject DistribuicaoFederal(string oferta, string sufixo, IEnumerable<string> modalidades) => new()
    {
        ["ofertaCursoCodigo"] = oferta,
        ["vagasOfertadasBase"] = 60,
        ["percentualDaReservaLegal"] = 0.75m,
        ["regraDistribuicao"] = Referencia(RegraDeDistribuicaoDeVagas.Lei12711.Codigo()),
        ["regraAjuste"] = Referencia(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo()),
        ["referenciaDemograficaCodigo"] = CatalogosDoEnvelopeFechado.CodigoDaReferenciaDemografica(sufixo),
        ["modalidades"] = new JsonArray([.. modalidades.Select(codigo => (JsonNode)new JsonObject { ["codigo"] = codigo })]),
    };

    private static JsonObject Referencia(string codigo) => new() { ["codigo"] = codigo, ["versao"] = "v1" };

    private static JsonObject Banca(string chave) => new()
    {
        ["chave"] = chave,
        ["tipoBancaCodigo"] = TipoDeBanca.AnaliseDocumental.Codigo(),
        ["modalidadesDaConvocacao"] = new JsonArray([.. new[] { ModalidadesFederaisLei12711.Ac }.Concat(ModalidadesFederaisLei12711.Codigos).Select(static codigo => (JsonNode?)JsonValue.Create(codigo))]),
        ["regraDeDeliberacao"] = JsonSerializer.SerializeToNode(PayloadsDoEnvelopeFechado.RegraDeDeliberacaoDaBanca()),
    };

    private async Task ConferirReferenciasAsync(Guid processoId, CatalogosDoEnvelopeFechado.CatalogosSemeados catalogos)
    {
        await using AsyncServiceScope escopo = fixture.Factory.Services.CreateAsyncScope();
        UniPlusDbContext banco = escopo.ServiceProvider.GetRequiredService<UniPlusDbContext>();
        ReferenciaRegra distribuicao = await RegraAsync(banco, RegraDeDistribuicaoDeVagas.Lei12711.Codigo());
        ReferenciaRegra ajuste = await RegraAsync(banco, RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo());
        List<ConfiguracaoDistribuicaoVagas> vagas = await banco.ConfiguracoesDistribuicaoVagas.AsNoTracking().Where(v => v.ProcessoSeletivoId == processoId).ToListAsync();
        vagas.Should().HaveCount(2);
        vagas.Select(v => v.OfertaCursoOrigemId).Should().OnlyHaveUniqueItems();
        vagas.Should().OnlyContain(v => v.RegraDistribuicao == distribuicao && v.RegraAjuste == ajuste);
        vagas.Should().OnlyContain(v => v.ReferenciaDemografica != null && v.ReferenciaDemografica.OrigemId == catalogos.ReferenciaReservaDemograficaId);
        List<EtapaProcesso> etapas = await banco.EtapasProcesso.AsNoTracking().Include(e => e.Bancas).Where(e => e.ProcessoSeletivoId == processoId).ToListAsync();
        EtapaProcesso etapa = etapas.Should().ContainSingle(e => e.Bancas.Count == 2).Subject;
        etapa.Bancas.Should().OnlyContain(b => b.Tipo.OrigemId == catalogos.TipoBancaId);
    }

    private static async Task<ReferenciaRegra> RegraAsync(UniPlusDbContext banco, string codigo) =>
        (await banco.RolDeRegras.SingleAsync(r => r.Codigo == codigo && r.Versao == "v1")).Referencia();
}
