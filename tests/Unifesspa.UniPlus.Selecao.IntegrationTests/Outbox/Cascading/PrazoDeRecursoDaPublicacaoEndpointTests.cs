namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O resultado preliminar publicado pelo endpoint grava um prazo de recurso, que a consulta mostra e nada altera depois.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class PrazoDeRecursoDaPublicacaoEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "O preliminar publicado mostra o prazo gravado, e a retificação que pede novo resultado não o altera nem o mostra no ciclo novo")]
    public async Task PreliminarPublicado_PrazoNaoMudaComARetificacao()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            fixture, nameof(PreliminarPublicado_PrazoNaoMudaComARetificacao));
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        Guid ato = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        PrazoGravado prazo = (await PrazosDeRecursoNoBanco.DoProcessoAsync(cenario.Servicos, processo.ProcessoId)).Should().ContainSingle().Subject;

        (prazo.AtoId, prazo.NumeroDaVersao).Should().Be((ato, 1));
        await ConferirNaConsultaAsync(processo, prazo);
        Result retificacao = await cenario.RetificarAsync(await processo.NovoDocumentoAsync(), declarandoOCicloNovo: true);

        retificacao.IsSuccess.Should().BeTrue(string.Join("; ", retificacao.Errors.Select(static erro => erro.Error.Code)));
        (await PrazosDeRecursoNoBanco.DoProcessoAsync(cenario.Servicos, processo.ProcessoId)).Should().Equal(prazo);
        (await PrazosMostradosAsync(processo)).Should().BeEmpty("o ciclo novo do resultado ainda não foi publicado");
    }

    [Fact(DisplayName = "Duas publicações simultâneas do mesmo preliminar gravam um ato e um prazo, e a segunda é recusada")]
    public async Task DuasPublicacoesSimultaneas_UmAtoEUmPrazo()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            fixture, nameof(DuasPublicacoesSimultaneas_UmAtoEUmPrazo));
        Guid item = cenario.Processo.Itens.PreliminarDaFase;
        Guid documentoDaSegunda = await cenario.Processo.DocumentoDoItemAsync();
        (Task<HttpResponseMessage> primeira, int pidDaPrimeira) = await PublicarSegurandoAConfirmacaoAsync(cenario, item);

        Task<HttpResponseMessage> segunda = cenario.PublicarOItemAsync(item, documentoDaSegunda);
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaPrimeira);
        cenario.RetencaoDaPublicacao.Liberar();

        await ConferirRespostasAsync(primeira, segunda);
        await ConferirGravadosAsync(cenario.Processo, item, quantidade: 1);
    }

    [Fact(DisplayName = "A falha ao gravar o prazo não deixa o ato gravado, e a publicação repetida depois grava os dois")]
    public async Task FalhaAoGravarOPrazo_NaoDeixaOAto()
    {
        ProcessoComResultadosPreliminares processo = await ProcessoComResultadosPreliminares.PublicadoAsync(fixture, nameof(FalhaAoGravarOPrazo_NaoDeixaOAto));
        Guid item = processo.Itens.PreliminarDaFase;
        await using (await FalhaForcadaAoGravarOPrazo.ArmarAsync(processo.Api.Services, processo.ProcessoId))
        {
            using HttpResponseMessage resposta = await PublicarProdutoDoEditalEndpointTests.PublicarAsync(
                processo.Client, processo.ProcessoId, item, await processo.DocumentoDoItemAsync());

            resposta.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            await ConferirGravadosAsync(processo, item, quantidade: 0);
        }

        await processo.PublicarOItemAsync(item);
        await ConferirGravadosAsync(processo, item, quantidade: 1);
    }

    private static async Task ConferirRespostasAsync(Task<HttpResponseMessage> primeira, Task<HttpResponseMessage> segunda)
    {
        using HttpResponseMessage aceita = await primeira;
        using HttpResponseMessage recusada = await segunda;

        aceita.StatusCode.Should().Be(HttpStatusCode.Created, await aceita.Content.ReadAsStringAsync());
        await PublicarAtoAvulsoEndpointTests.ExigirProblemaAsync(recusada, "uniplus.selecao.ato_do_processo.produto_ja_publicado");
    }

    private static async Task ConferirGravadosAsync(ProcessoComResultadosPreliminares processo, Guid item, int quantidade)
    {
        (await PublicarProdutoDoEditalEndpointTests.ContarAtosDoItemAsync(processo.Api, processo.ProcessoId, item)).Should().Be(quantidade);
        (await PrazosDeRecursoNoBanco.DoProcessoAsync(processo.Api.Services, processo.ProcessoId)).Should().HaveCount(quantidade);
    }

    /// <summary>Deixa a primeira publicação parada na confirmação, com a trava do processo, e devolve a conexão que a atende.</summary>
    private static async Task<(Task<HttpResponseMessage> Publicacao, int PidDaConexao)> PublicarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario, Guid item)
    {
        Guid documento = await cenario.Processo.DocumentoDoItemAsync();
        cenario.RetencaoDaPublicacao.Armar(cenario.Processo.ProcessoId, (await cenario.Processo.IdentidadeAsync(item)).Chave);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(item, documento);
        Task<int> retida = cenario.RetencaoDaPublicacao.AguardarRetidaAsync();
        await Task.WhenAny(retida, publicacao);
        publicacao.IsCompleted.Should().BeFalse("a primeira publicação devia parar na confirmação");

        return (publicacao, await retida);
    }

    private static async Task ConferirNaConsultaAsync(ProcessoComResultadosPreliminares processo, PrazoGravado gravado)
    {
        JsonElement prazo = (await PrazosMostradosAsync(processo)).Should().ContainSingle().Subject;

        prazo.GetProperty("inicioDaAdmissao").GetDateTimeOffset().Should().Be(gravado.InicioDaAdmissao);
        prazo.GetProperty("inicioDaContagem").GetDateTimeOffset().Should().Be(gravado.InicioDaContagem);
        prazo.GetProperty("encerraEm").GetDateTimeOffset().Should().Be(gravado.FimExclusivo);
    }

    private static async Task<JsonElement[]> PrazosMostradosAsync(ProcessoComResultadosPreliminares processo)
    {
        JsonElement fases = (await PublicarProdutoDoEditalEndpointTests.ConsultarItensAsync(processo.Client, processo.ProcessoId)).GetProperty("fases");

        return [.. fases.EnumerateArray().SelectMany(static fase => fase.GetProperty("produtos").EnumerateArray())
            .Select(static produto => produto.GetProperty("prazoDeRecurso"))
            .Where(static prazo => prazo.ValueKind != JsonValueKind.Null)];
    }
}
