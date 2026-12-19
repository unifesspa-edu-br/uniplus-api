namespace Unifesspa.UniPlus.Selecao.IntegrationTests.RolDeRegras;

using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.Publicacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos.ClienteDoRascunhoDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class PublicacaoDoFormularioDoRecursoTests(CascadingFixture fixture) : IAsyncLifetime, IAsyncDisposable
{
    private const string Conta = "conta_ficticia_formulario_recurso";
    private readonly CenarioDaPublicacaoDoRascunho _cenario = new(fixture, comCicloDeRecurso: true);

    public Task InitializeAsync() => _cenario.ConcederConfigurarEPublicarAsync(Conta, UnidadesDeTeste.Ceps.OrigemId);
    Task IAsyncLifetime.DisposeAsync() => _cenario.DisposeAsync().AsTask();
    public ValueTask DisposeAsync() => _cenario.DisposeAsync();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publicar_RecursoSemFormulario_RecusaNoCampo(bool fase)
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await CriarAsync(fase, null);
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().Equal((FormularioDoRecursoErrorCodes.NaoDeclarado, Campo(fase)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publicar_FormularioInexistente_RecusaNoCampo(bool fase)
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await CriarAsync(fase, "INEXISTENTE");
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().Equal((FormularioDoRecursoErrorCodes.Inexistente, Campo(fase)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publicar_FormularioDeOutraFaseEObrigatorio_AcumulaRecusas(bool fase)
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await CriarAsync(fase, "INSCRICAO");
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().Equal(
            (FormularioDoRecursoErrorCodes.DeOutraFase, Campo(fase)), (FormularioDoRecursoErrorCodes.Obrigatorio, Campo(fase)));
    }

    [Theory]
    [InlineData(true, true, FormularioDoRecursoErrorCodes.Obrigatorio)]
    [InlineData(false, true, FormularioDoRecursoErrorCodes.Obrigatorio)]
    [InlineData(true, false, FormularioDoRecursoErrorCodes.DeOutraFase)]
    [InlineData(false, false, FormularioDoRecursoErrorCodes.DeOutraFase)]
    public async Task Publicar_FormularioObrigatorioOuDeOutraFase_RecusaNoCampo(bool fase, bool obrigatorio, string codigo)
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await _cenario.CriarRascunhoCompletoAsync(Conta, documento =>
        {
            Preparar(documento, fase, "RECURSO_RESULTADO");
            if (!fase) { PreservarFormularioDaFase(documento); }
            AjustarFormulario(documento, obrigatorio);
        });
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        Causas(await Corpo(resposta)).Should().Equal((codigo, Campo(fase)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Publicar_FormularioValido_Publica(bool fase)
    {
        CenarioDaPublicacaoDoRascunho.RascunhoPronto rascunho = await CriarAsync(fase, "RECURSO_RESULTADO");
        using HttpResponseMessage resposta = await _cenario.PublicarAsync(Conta, rascunho);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private Task<CenarioDaPublicacaoDoRascunho.RascunhoPronto> CriarAsync(bool fase, string? codigo) =>
        _cenario.CriarRascunhoCompletoAsync(Conta, documento => Preparar(documento, fase, codigo));

    private static void Preparar(JsonObject documento, bool fase, string? codigo)
    {
        JsonObject faseDoRecurso = documento["cronograma"]!["fases"]![0]!.AsObject();
        JsonObject recurso = faseDoRecurso["regraRecurso"]!.AsObject();
        if (!fase) { recurso = recurso.DeepClone().AsObject(); }
        if (codigo is null) { recurso.Remove("formularioCodigo"); }
        else { recurso["formularioCodigo"] = codigo; }
        if (!fase) { MoverParaEtapa(documento, faseDoRecurso, recurso); }
    }

    private static void MoverParaEtapa(JsonObject documento, JsonObject fase, JsonObject recurso)
    {
        JsonObject etapa = documento["etapas"]![0]!.AsObject();
        JsonObject copia = recurso.DeepClone().AsObject();
        copia.Remove("procedimentosDeRecurso");
        etapa["publicacoesPrevistas"] = new JsonArray(
            new JsonObject { ["atoCodigo"] = copia["publicacaoDeReferenciaAtoCodigo"]!.GetValue<string>(), ["papel"] = "PRELIMINAR" },
            new JsonObject { ["atoCodigo"] = copia["publicacaoDeReferenciaAtoCodigo"]!.GetValue<string>(), ["papel"] = "DEFINITIVO" });
        etapa["recursos"] = new JsonArray(copia);
    }

    private static void AjustarFormulario(JsonObject documento, bool obrigatorio)
    {
        JsonObject formulario = documento["formularios"]!.AsArray().Single(f => f!["codigo"]!.GetValue<string>() == "RECURSO_RESULTADO")!.AsObject();
        formulario["obrigatorio"] = obrigatorio;
        if (!obrigatorio) { formulario["faseChave"] = documento["cronograma"]!["fases"]![1]!["chave"]!.GetValue<string>(); }
    }

    private static void PreservarFormularioDaFase(JsonObject documento)
    {
        JsonArray formularios = documento["formularios"]!.AsArray();
        JsonObject copia = formularios.Single(f => f!["codigo"]!.GetValue<string>() == "RECURSO_RESULTADO")!.DeepClone().AsObject();
        copia["codigo"] = "RECURSO_DA_FASE";
        formularios.Add(copia);
        documento["cronograma"]!["fases"]![0]!["regraRecurso"]!["formularioCodigo"] = "RECURSO_DA_FASE";
    }

    private static string Campo(bool fase) => fase ? "/cronograma/fases/0/regraRecurso/formularioCodigo" : "/etapas/0/recursos/0/formularioCodigo";
    private static IEnumerable<(string? Codigo, string? Campo)> Causas(JsonElement corpo) =>
        corpo.GetProperty("errors").EnumerateArray().Select(erro => (erro.GetProperty("code").GetString(), erro.GetProperty("field").GetString()));
}
