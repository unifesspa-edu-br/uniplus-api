namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RecusaLida;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A publicação do resultado preliminar de um item e a retificação que prorroga a fase chegam ao mesmo tempo, em duas conexões.
/// Quem pega a trava do processo primeiro decide: a retificação que espera a publicação já a enxerga e exige declarar o ciclo
/// novo; a publicação que espera a retificação decide sobre a versão nova. Cada ordem é provada por sinais do banco e das
/// confirmações retidas, sem espera por tempo.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloNovoRetificacaoComPublicacaoConcorrenteTests
{
    private readonly CascadingFixture _fixture;

    public CicloNovoRetificacaoComPublicacaoConcorrenteTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A publicação do preliminar que tem a trava primeiro faz a retificação, que esperou, exigir o ciclo novo: sem declarar, é recusada e nada é gravado")]
    public async Task PublicacaoPrimeiro_RetificacaoSemDeclararERecusada()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(PublicacaoPrimeiro_RetificacaoSemDeclararERecusada));

        (Task<HttpResponseMessage> publicacao, Task<Result> retificacao) = await RetificarEnquantoAPublicacaoSeguraAsync(cenario, declarandoOCicloNovo: false);
        cenario.RetencaoDaPublicacao.Liberar();

        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        Result resultado = await retificacao;
        resultado.IsFailure.Should().BeTrue("a publicação confirmou antes: o preliminar está aberto e o ciclo novo não foi declarado");
        resultado.Errors.Select(static erro => erro.Error.Code).Should().Contain(RetificacaoErrorCodes.CicloNovoNaoDeclarado);
        (await VersoesAsync(_fixture, cenario.Processo.ProcessoId)).Should().Be(1, "a retificação recusada não grava versão");
    }

    [Fact(DisplayName = "A publicação do preliminar que tem a trava primeiro e a retificação que declara o ciclo novo: a retificação espera, é aceita e guarda o ciclo")]
    public async Task PublicacaoPrimeiro_RetificacaoQueDeclaraEAceita()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(PublicacaoPrimeiro_RetificacaoQueDeclaraEAceita));

        (Task<HttpResponseMessage> publicacao, Task<Result> retificacao) = await RetificarEnquantoAPublicacaoSeguraAsync(cenario, declarandoOCicloNovo: true);
        cenario.RetencaoDaPublicacao.Liberar();

        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await retificacao).IsSuccess.Should().BeTrue();
        List<VersaoConfiguracao> versoes = await VersoesEmOrdemAsync(_fixture, cenario.Processo.ProcessoId);
        versoes.Should().HaveCount(2);
        IdentidadeDoItemDoEdital item = await cenario.Processo.IdentidadeAsync(cenario.Processo.Itens.PreliminarDaFase);
        ApoioDoEnvelopeCodec.Reidratado(versoes[1]).Retificacao!.CiclosNovos.Should().Equal(item);
    }

    [Fact(DisplayName = "A retificação que tem a trava primeiro faz a publicação do preliminar esperar e decidir sobre a versão nova, e ela é aceita")]
    public async Task RetificacaoPrimeiro_PublicacaoEsperaEDecideSobreAVersaoNova()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(RetificacaoPrimeiro_PublicacaoEsperaEDecideSobreAVersaoNova));
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        (Task<Result> retificacao, int pidDaRetificacao) = await RetificarSegurandoAConfirmacaoAsync(cenario);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(processo.Itens.PreliminarDaFase, await processo.DocumentoDoItemAsync());
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaRetificacao);

        publicacao.IsCompleted.Should().BeFalse("a publicação espera a retificação, que tem a trava do processo");
        (await VersoesAsync(_fixture, processo.ProcessoId)).Should().Be(1, "a versão nova só aparece depois da confirmação");
        cenario.RetencaoDaRetificacao.Liberar();

        (await retificacao).IsSuccess.Should().BeTrue();
        await ConferirPublicacaoAceitaSobreAVersaoNovaAsync(cenario, publicacao);
    }

    private async Task ConferirPublicacaoAceitaSobreAVersaoNovaAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario, Task<HttpResponseMessage> publicacao)
    {
        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await VersoesAsync(_fixture, cenario.Processo.ProcessoId)).Should().Be(2);
        IdentidadeDoItemDoEdital item = await cenario.Processo.IdentidadeAsync(cenario.Processo.Itens.PreliminarDaFase);
        IReadOnlyList<(string Tipo, string? Item)> atos = await EstadoGravadoDoProcesso.AtosEmOrdemDeRegistroAsync(cenario.Servicos, cenario.Processo.ProcessoId);
        atos.Should().Equal(
            [(DadosDoAtoDeTeste.TipoAbertura, null), (DadosDoAtoDeTeste.TipoRetificacao, null), (ProcessoComResultadosPreliminares.TipoDaFase, item.Chave)],
            "o ato da retificação foi registrado antes do ato do item, que esperou a trava e foi decidido com a versão nova já confirmada");
    }

    /// <summary>
    /// Deixa a confirmação da publicação do preliminar da fase retida e dispara a retificação que a espera, só depois de o banco
    /// mostrar uma sessão parada na trava da publicação.
    /// </summary>
    private static async Task<(Task<HttpResponseMessage> Publicacao, Task<Result> Retificacao)> RetificarEnquantoAPublicacaoSeguraAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario, bool declarandoOCicloNovo)
    {
        Guid documentoDaRetificacao = await cenario.Processo.NovoDocumentoAsync();
        (Task<HttpResponseMessage> publicacao, int pidDaPublicacao) = await PublicarSegurandoAConfirmacaoAsync(cenario);
        Task<Result> retificacao = cenario.RetificarAsync(documentoDaRetificacao, declarandoOCicloNovo);
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaPublicacao);
        retificacao.IsCompleted.Should().BeFalse("a retificação espera a publicação, que tem a trava do processo");

        return (publicacao, retificacao);
    }

    /// <summary>Deixa a confirmação da retificação retida, com a trava do processo, e devolve o processo do banco que a atende.</summary>
    private static async Task<(Task<Result> Retificacao, int PidDaConexao)> RetificarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        Guid documentoDaRetificacao = await cenario.Processo.NovoDocumentoAsync();
        cenario.RetencaoDaRetificacao.Armar(cenario.Processo.ProcessoId, ComportamentoNaConfirmacao.Reter);
        Task<Result> retificacao = cenario.RetificarAsync(documentoDaRetificacao, declarandoOCicloNovo: false);
        Task<ConteudoDaTransacaoDaRetificacao> retida = cenario.RetencaoDaRetificacao.AguardarObservadoAsync();
        await Task.WhenAny(retida, retificacao);
        retificacao.IsCompleted.Should().BeFalse("a retificação devia parar na confirmação");

        return (retificacao, (await retida).PidDaConexao);
    }

    /// <summary>Deixa a confirmação da publicação do preliminar da fase retida, com a trava do processo, e devolve o processo do banco que a atende.</summary>
    private static async Task<(Task<HttpResponseMessage> Publicacao, int PidDaConexao)> PublicarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        Guid documentoDoItem = await processo.DocumentoDoItemAsync();
        IdentidadeDoItemDoEdital item = await processo.IdentidadeAsync(processo.Itens.PreliminarDaFase);
        cenario.RetencaoDaPublicacao.Armar(processo.ProcessoId, item.Chave);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(processo.Itens.PreliminarDaFase, documentoDoItem);
        Task<int> retida = cenario.RetencaoDaPublicacao.AguardarRetidaAsync();
        await Task.WhenAny(retida, publicacao);
        publicacao.IsCompleted.Should().BeFalse("a publicação devia parar na confirmação");

        return (publicacao, await retida);
    }
}
