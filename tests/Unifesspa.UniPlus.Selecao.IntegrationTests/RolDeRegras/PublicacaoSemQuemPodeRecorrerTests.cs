namespace Unifesspa.UniPlus.Selecao.IntegrationTests.RolDeRegras;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoSemQuemPodeRecorrerTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_recurso";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Fact]
    public async Task Publicar_RegraDeRecursoDaFaseSemQuemPodeRecorrer_RecusaNoDocumento()
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, InserirRecursoDaFase);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().BeEquivalentTo([
            (CodigoDaRecusa("RegraRecursoFase"), "/cronograma/fases/0/regraRecurso/quemPodeRecorrer")]);
    }

    [Fact]
    public async Task Publicar_RecursoDaEtapaSemQuemPodeRecorrer_RecusaNoDocumento()
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, InserirRecursoDaEtapa);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().BeEquivalentTo([
            (CodigoDaRecusa("RecursoDaEtapa"), "/etapas/0/recursos/0/quemPodeRecorrer")]);
    }

    private static void InserirRecursoDaFase(JsonObject documento)
    {
        JsonObject fase = documento["cronograma"]!["fases"]![0]!.AsObject();
        AcrescentarPublicacaoPreliminar(fase);
        JsonObject recurso = Recurso();
        recurso["procedimentosDeRecurso"] = new JsonArray(new JsonObject
        {
            ["tipoDeDecisao"] = "HOMOLOGACAO_DAS_INSCRICOES",
            ["regra"] = new JsonObject { ["codigo"] = "PROCEDIMENTO_RECURSO_RECORRECAO", ["versao"] = "v1" },
        });
        fase["regraRecurso"] = recurso;
    }

    private static void InserirRecursoDaEtapa(JsonObject documento)
    {
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        AcrescentarPublicacaoPreliminar(etapa);
        etapa["publicacoesPrevistas"]!.AsArray().Add(new JsonObject { ["atoCodigo"] = "RESULTADO_CLASSIFICACAO", ["papel"] = "DEFINITIVO" });
        etapa["recursos"] = new JsonArray(Recurso());
    }

    private static void AcrescentarPublicacaoPreliminar(JsonObject lugar)
    {
        JsonArray publicacoes = lugar["publicacoesPrevistas"] as JsonArray ?? new JsonArray();
        if (lugar["publicacoesPrevistas"] is null) { lugar["publicacoesPrevistas"] = publicacoes; }
        if (!publicacoes.Any(p => p!["atoCodigo"]!.GetValue<string>() == "RESULTADO_CLASSIFICACAO"
            && p["papel"]!.GetValue<string>() == "PRELIMINAR"))
        {
            publicacoes.Add(new JsonObject { ["atoCodigo"] = "RESULTADO_CLASSIFICACAO", ["papel"] = "PRELIMINAR" });
        }
    }

    private static JsonObject Recurso() => new()
    {
        ["regraCodigo"] = "RECURSO_PRAZO_CONTADO_DA_PUBLICACAO_DO_ATO",
        ["regraVersao"] = "v1",
        ["prazoValor"] = 48,
        ["prazoUnidade"] = "HORAS",
        ["publicacaoDeReferenciaAtoCodigo"] = "RESULTADO_CLASSIFICACAO",
        ["formularioCodigo"] = "RECURSO_RESULTADO",
        ["admiteInstanciaSuperior"] = false,
        ["efeitoSuspensivo"] = "SEM_EFEITO_SUSPENSIVO",
        ["guardaDaVaga"] = "NAO_GUARDA",
    };

    private static string CodigoDaRecusa(string origem)
    {
        IDomainErrorMapper mapper = MapperDoModuloDeTeste.Criar();
        mapper.TryGetMapping($"{origem}.{MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado}", out DomainErrorMapping? mapeamento).Should().BeTrue();
        return mapeamento!.Code;
    }

    private static IEnumerable<(string? Codigo, string? Campo)> Causas(JsonElement corpo) =>
        corpo.GetProperty("errors").EnumerateArray().Select(erro => (erro.GetProperty("code").GetString(), erro.GetProperty("field").GetString()));
}
