namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O resultado de uma fase organizada em chamadas, na consulta dos itens previstos e na publicação do ato.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class ResultadoDeFaseEmChamadasEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O resultado da fase em chamadas pede a chamada na consulta e na publicação, e nenhum ato é registrado; o das outras fases sai como antes")]
    public async Task Publicar_SemChamada_RecusaSoOResultadoDaFaseEmChamadas()
    {
        CascadingApiFactory api = fixture.Factory;
        await TiposDeAtoSeeder.SemearAsync(api.Services);
        using HttpClient cliente = api.CreateClient();
        (Guid processoId, _) = await PublicacaoDeAtosDeTeste.PublicarAsync(api, cliente, Opcoes());
        Guid emChamadas = await ItemDaFaseAsync(cliente, processoId, "HABILITACAO", "DEFINITIVO");
        Guid semChamadas = await ItemDaFaseAsync(cliente, processoId, "RESULTADO_FINAL", "PRELIMINAR");

        JsonElement consultado = await PublicarProdutoDoEditalEndpointTests.ItemAsync(cliente, processoId, emChamadas);
        using HttpResponseMessage recusada = await PublicarAsync(api, cliente, processoId, emChamadas);
        using HttpResponseMessage aceita = await PublicarAsync(api, cliente, processoId, semChamadas);

        consultado.GetProperty("podePublicar").GetBoolean().Should().BeFalse();
        consultado.GetProperty("impedimento").GetProperty("motivo").GetProperty("codigo").GetString().Should().Be("CHAMADA_NAO_INDICADA");
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(recusada, "uniplus.selecao.ato_do_processo.chamada_nao_indicada");
        (await PublicarProdutoDoEditalEndpointTests.ContarAtosDoItemAsync(api, processoId, emChamadas)).Should().Be(0);
        aceita.StatusCode.Should().Be(HttpStatusCode.Created, await aceita.Content.ReadAsStringAsync());
    }

    private static OpcoesDoProcessoSeletivoPublicavel Opcoes() => new()
    {
        Nome = $"Resultado por chamada {Guid.CreateVersion7()}",
        ProdutosDaFase = PublicarProdutoDoEditalEndpointTests.ProdutosDaHomologacao(),
        FasesAdicionais = [FaseEmChamadas()],
        Complementar = static processo => FormularioDeTeste.GarantirFormulario(processo, PapelDoFormularioDeTeste.Habilitacao),
    };

    private static FaseCronograma FaseEmChamadas()
    {
        DateTimeOffset inicio = new(2027, 6, 1, 0, 0, 0, TimeSpan.Zero);

        return FaseCronograma.Criar(
            ChaveLocal.Criar("fase_habilitacao").Value!,
            FaseDoCronogramaPublicavelDeTeste.OrigemNoEdital("HABILITACAO") with { OrganizadaEmChamadas = true },
            new DecisoesDeCronogramaDaFase(2, inicio, inicio.AddDays(10), UnidadesDeTeste.Ceps),
            new PublicacoesDaFase([ProdutoDaFase.Criar(DadosDoAtoDeTeste.TipoResultadoDaClassificacao, PapelDaPublicacaoPrevista.Definitivo)], null),
            bancasRequeridas: []).Value!;
    }

    private static async Task<Guid> ItemDaFaseAsync(HttpClient cliente, Guid processoId, string fase, string papel) =>
        (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(cliente, processoId)).GetProperty("fases").EnumerateArray()
            .Single(item => item.GetProperty("codigo").GetString() == fase)
            .GetProperty("produtos").EnumerateArray()
            .Single(item => item.GetProperty("papel").GetProperty("codigo").GetString() == papel).GetProperty("id").GetGuid();

    private static async Task<HttpResponseMessage> PublicarAsync(CascadingApiFactory api, HttpClient cliente, Guid processoId, Guid itemId) =>
        await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            cliente, processoId, itemId,
            await PublicarAtoAvulsoEndpointTests.SemearDocumentoAsync(api, processoId, TiposDeMidiaDeArquivo.Pdf, "lista.pdf"));
}
