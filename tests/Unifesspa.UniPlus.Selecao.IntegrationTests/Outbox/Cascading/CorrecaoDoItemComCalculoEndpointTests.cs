namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Publicacoes.Contracts;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RegistroPelaPortaDeTeste;

/// <summary>Contra o host real, a correção de um item publica o mesmo cálculo do ato que corrige, na mesma gravação do ato.</summary>
[Collection(CascadingCollection.Name)]
public sealed class CorrecaoDoItemComCalculoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "A correção e a correção da correção ficam ligadas ao cálculo da publicação original")]
    public async Task CorrecoesSeguidas_RepetemOCalculo()
    {
        ItemPublicadoComCalculo item = await ItemPublicadoComCalculo.CriarAsync(fixture, nameof(CorrecoesSeguidas_RepetemOCalculo));

        Guid primeira = await AtoAceitoAsync(await item.CorrigirAsync(item.Original));
        Guid segunda = await AtoAceitoAsync(await item.CorrigirAsync(primeira));

        (await item.CalculosPorAtoAsync()).Should().BeEquivalentTo(
            new Dictionary<Guid, Guid> { [item.Original] = item.Calculo, [primeira] = item.Calculo, [segunda] = item.Calculo });
    }

    [Fact(DisplayName = "O item que não divulga a classificação sai sem cálculo, e a correção dele também")]
    public async Task PublicacaoSemCalculo_ECorrecaoDela_NaoGravamLigacao()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(PublicacaoSemCalculo_ECorrecaoDela_NaoGravamLigacao));
        Guid original = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);

        await AtoAceitoAsync(await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
            processo.Client, processo.ProcessoId, processo.Itens.PreliminarDaFase, await processo.DocumentoDoItemAsync(),
            new PublicarProdutoDoEditalEndpointTests.OpcoesDaPublicacao(AtoCorrigidoId: original, Motivo: "Erro de digitação")));

        (await ItemPublicadoComCalculo.CalculosPorAtoAsync(processo)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A correção recusada pelo registro central não deixa ato nem ligação")]
    public async Task RegistroCentralRecusa_NaoDeixaLigacao()
    {
        ItemPublicadoComCalculo item = await ItemPublicadoComCalculo.CriarAsync(fixture, nameof(RegistroCentralRecusa_NaoDeixaLigacao));
        await RegistrarEGravarAsync(item.Processo.Api, RetificacaoPorOutroCaminho(item));

        using HttpResponseMessage resposta = await item.CorrigirAsync(item.Original);

        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(resposta, "uniplus.publicacoes.ato_normativo.ato_ja_retificado", HttpStatusCode.Conflict);
        await ExigirSoAOriginalAsync(item);
    }

    [Fact(DisplayName = "A falha ao gravar a ligação não deixa a correção gravada, e a correção repetida depois grava as duas")]
    public async Task FalhaAoGravarALigacao_NaoDeixaACorrecao()
    {
        ItemPublicadoComCalculo item = await ItemPublicadoComCalculo.CriarAsync(fixture, nameof(FalhaAoGravarALigacao_NaoDeixaACorrecao));
        await item.ComFalhaAoGravarALigacaoAsync(async () =>
        {
            using HttpResponseMessage resposta = await item.CorrigirAsync(item.Original);
            resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        });
        await ExigirSoAOriginalAsync(item);

        Guid correcao = await AtoAceitoAsync(await item.CorrigirAsync(item.Original));

        (await item.CalculosPorAtoAsync()).Should().HaveCount(2).And.Contain(correcao, item.Calculo);
    }

    [Fact(DisplayName = "De duas correções simultâneas do mesmo ato, uma é aceita com o cálculo e a outra não deixa ligação")]
    public async Task CorrecoesSimultaneas_SoAAceitaFicaLigada()
    {
        ItemPublicadoComCalculo item = await ItemPublicadoComCalculo.CriarAsync(fixture, nameof(CorrecoesSimultaneas_SoAAceitaFicaLigada));
        Guid[] documentos = [await item.Processo.DocumentoDoItemAsync(), await item.Processo.DocumentoDoItemAsync()];

        HttpResponseMessage[] respostas = await Task.WhenAll(documentos.Select(documento => item.CorrigirAsync(item.Original, documento)));

        await PublicarAtoAvulsoEndpointTests.ExigirUmaAceitaEUmaRecusadaAsync(respostas, "uniplus.selecao.ato_do_processo.ato_corrigido_ja_corrigido");
        (await item.ContarCorrecoesAsync()).Should().Be(1);
        (await item.CalculosPorAtoAsync()).Should().HaveCount(2).And.OnlyContain(par => par.Value == item.Calculo);
    }

    private static AtoNormativoPublicado RetificacaoPorOutroCaminho(ItemPublicadoComCalculo item) =>
        AtoDoProcesso(item.Processo.ProcessoId, ProcessoComResultadosPreliminares.TipoDaFase, "333/2026", new AtributosDoTipoAto(false, false, false, null)) with
        {
            Retificacao = new RetificacaoDoAto(item.Original, "Retificação registrada por outro caminho"),
            Vinculos = [],
        };

    private static async Task ExigirSoAOriginalAsync(ItemPublicadoComCalculo item)
    {
        (await item.ContarCorrecoesAsync()).Should().Be(0);
        (await item.CalculosPorAtoAsync()).Should().ContainSingle().Which.Key.Should().Be(item.Original);
    }

    private static async Task<Guid> AtoAceitoAsync(HttpResponseMessage resposta)
    {
        using (resposta)
        {
            resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
            return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
        }
    }
}
