namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

/// <summary>
/// O recurso contra a habilitação, apresentado pelas rotas, consultado pela pessoa candidata antes e depois do definitivo publicado.
/// Pessoas fictícias.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class DecisaoDoRecursoDaHabilitacaoPeloEndpointTests(CascadingFixture fixture)
{
    [Theory(DisplayName = "No recurso contra a habilitação, a pessoa só recebe a decisão depois do definitivo publicado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Obter_RecursoDaHabilitacao_MostraADecisaoSoDepoisDoDefinitivo(bool porUmaSoPessoa)
    {
        await using ResultadoIndeferidoNaAnaliseDeTeste cenario = await CriarAsync(porUmaSoPessoa);
        Guid arquivo = await cenario.RecorrerComOLaudoAnexadoAsync();
        Dictionary<string, string> semJulgar = await cenario.ConsultarComoCandidataAsync(arquivo);
        JsonElement antes = await cenario.ObterRecursoComoCandidataAsync();

        await cenario.DecidirORecursoAsync(porUmaSoPessoa);
        (await cenario.ConsultarComoCandidataAsync(arquivo)).Should().BeEquivalentTo(semJulgar);
        DateTimeOffset publicadoEm = await cenario.PublicarODefinitivoAsync();

        JsonElement decisao = ExigirDecisaoPublicada(await cenario.ObterRecursoComoCandidataAsync(), antes);
        ConferirConteudo(decisao, cenario.Motivo);
        decisao.GetProperty("publicadaEm").GetDateTimeOffset().Should().Be(publicadoEm);
    }

    private Task<ResultadoIndeferidoNaAnaliseDeTeste> CriarAsync(bool porUmaSoPessoa) => porUmaSoPessoa
        ? ResultadoIndeferidoNaAnaliseDeTeste.CriarComRegraDosRecursosAsync(fixture, DecisaoPorUmaSoPessoaEndpointTests.UmaSoPessoaDecide())
        : ResultadoIndeferidoNaAnaliseDeTeste.CriarAsync(fixture);

    // A única decisão publicada é a da decisão que o recurso contesta, e antes não havia nenhuma.
    private static JsonElement ExigirDecisaoPublicada(JsonElement publicado, JsonElement antes)
    {
        antes.GetProperty("decisoesPublicadas").GetArrayLength().Should().Be(0);
        JsonElement decisao = publicado.GetProperty("decisoesPublicadas").EnumerateArray().Should().ContainSingle().Subject;
        decisao.GetProperty("decisao").GetRawText().Should().Be(antes.GetProperty("decisoes")[0].GetRawText());
        return decisao;
    }

    private static void ConferirConteudo(JsonElement decisao, MotivoDeDecisao motivo)
    {
        (Texto(decisao, "resultado", "codigo"), Texto(decisao, "motivo", "codigo"), Texto(decisao, "motivo", "descricao"))
            .Should().Be(("INDEFERIDO", motivo.Codigo.Valor, motivo.Descricao));
        decisao.GetProperty("justificativa").GetString().Should().Be(DecisaoLegivelDeTeste.Justificativa);
        (Texto(decisao, "banca", "codigo"), decisao.GetProperty("unidadeResponsavel").GetString())
            .Should().Be(("BANCA_ANALISE_RECURSOS", "Centro de Processos Seletivos"));
    }

    private static string? Texto(JsonElement decisao, string campo, string subcampo) =>
        decisao.GetProperty(campo).GetProperty(subcampo).GetString();
}
