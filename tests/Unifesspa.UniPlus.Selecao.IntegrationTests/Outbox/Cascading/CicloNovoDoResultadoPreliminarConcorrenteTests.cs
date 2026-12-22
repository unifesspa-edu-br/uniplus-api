namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading.RetificacaoDeProcessoPublicadoDeTeste;

/// <summary>
/// A publicação do novo preliminar do ciclo 2 e uma retificação que declara o ciclo novo de novo chegam ao mesmo tempo, em duas
/// conexões. Quem pega a trava do processo primeiro decide: a retificação que espera a publicação já enxerga o ciclo 2 publicado e
/// abre o ciclo 3; a publicação que espera a retificação decide sobre a versão nova e continua no ciclo 2. Cada ordem é provada por
/// sinais do banco e das confirmações retidas, sem espera por tempo.
/// </summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "OutboxCapability")]
public sealed class CicloNovoDoResultadoPreliminarConcorrenteTests
{
    private const string NumeroDaSegundaRetificacao = "002/2026-R2";
    private const int VersaoDaSegundaRetificacao = 3;

    private readonly CascadingFixture _fixture;

    public CicloNovoDoResultadoPreliminarConcorrenteTests(CascadingFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "A publicação do ciclo 2 que tem a trava primeiro faz a retificação que declara o ciclo novo esperar, e ela abre o ciclo 3 ligado ao ciclo 2")]
    public async Task PublicacaoPrimeiro_RetificacaoAbreOCicloTres()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(PublicacaoPrimeiro_RetificacaoAbreOCicloTres));
        ProcessoComCicloNovoAberto apoio = await ComCicloNovoAbertoAsync(cenario);
        Guid documentoDaRetificacao = await cenario.Processo.NovoDocumentoAsync();
        (Task<HttpResponseMessage> publicacao, int pidDaPublicacao) = await PublicarSegurandoAConfirmacaoAsync(cenario);

        Task<Result> retificacao = cenario.RetificarAsync(documentoDaRetificacao, declarandoOCicloNovo: true, NumeroDaSegundaRetificacao);
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaPublicacao);
        retificacao.IsCompleted.Should().BeFalse("a retificação espera a publicação, que tem a trava do processo");
        cenario.RetencaoDaPublicacao.Liberar();

        Guid cicloDois = await AtoAceitoAsync(publicacao);
        (await retificacao).IsSuccess.Should().BeTrue();
        await ConferirCicloTresAbertoAsync(apoio, cicloDois);
        await ConferirPrazosAsync(cenario, (apoio.PublicacaoDoCicloUm, 1), (cicloDois, VersaoDaSegundaRetificacao - 1));
    }

    [Fact(DisplayName = "A retificação que declara o ciclo novo de novo e tem a trava primeiro faz a publicação esperar, e a publicação sai no mesmo ciclo 2")]
    public async Task RetificacaoPrimeiro_PublicacaoSaiNoMesmoCicloDois()
    {
        await using CenarioDaPublicacaoConcorrenteComARetificacao cenario = await CenarioDaPublicacaoConcorrenteComARetificacao.CriarAsync(
            _fixture, nameof(RetificacaoPrimeiro_PublicacaoSaiNoMesmoCicloDois));
        ProcessoComCicloNovoAberto apoio = await ComCicloNovoAbertoAsync(cenario);
        (Task<Result> retificacao, int pidDaRetificacao) = await RetificarSegurandoAConfirmacaoAsync(cenario);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(apoio.PreliminarDaFase, await cenario.Processo.DocumentoDoItemAsync());
        await cenario.AguardarOutraOperacaoEsperandoAsync(pidDaRetificacao);
        await ConferirPublicacaoEsperandoAsync(cenario, publicacao);
        cenario.RetencaoDaRetificacao.Liberar();

        (await retificacao).IsSuccess.Should().BeTrue();
        Guid cicloDois = await AtoAceitoAsync(publicacao);
        (await VersoesAsync(_fixture, cenario.Processo.ProcessoId)).Should().Be(VersaoDaSegundaRetificacao);
        await ConferirSoOCicloDoisPublicadoAsync(apoio, cicloDois);
        await ConferirPrazosAsync(cenario, (apoio.PublicacaoDoCicloUm, 1), (cicloDois, VersaoDaSegundaRetificacao));
    }

    /// <summary>Cada ciclo abre o seu prazo, regido pela versão que vigorava quando a publicação obteve a trava do processo.</summary>
    private static async Task ConferirPrazosAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario, params (Guid Ato, int Versao)[] esperados) =>
        (await PrazosDeRecursoNoBanco.DoProcessoAsync(cenario.Servicos, cenario.Processo.ProcessoId))
            .Select(static prazo => (prazo.AtoId, prazo.NumeroDaVersao)).Should().BeEquivalentTo(esperados);

    private async Task ConferirPublicacaoEsperandoAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario, Task<HttpResponseMessage> publicacao)
    {
        publicacao.IsCompleted.Should().BeFalse("a publicação espera a retificação, que tem a trava do processo");
        (await VersoesAsync(_fixture, cenario.Processo.ProcessoId)).Should().Be(VersaoDaSegundaRetificacao - 1, "a versão nova só aparece depois da confirmação");
    }

    private static async Task ConferirCicloTresAbertoAsync(ProcessoComCicloNovoAberto apoio, Guid cicloDois)
    {
        (await apoio.ItemAsync(apoio.PreliminarDaFase)).Should()
            .BeEquivalentTo(
                new ItemPrevistoLido("ABERTO", 3, null, [apoio.PublicacaoDoCicloUm, cicloDois], true, null, null),
                static opcoes => opcoes.WithStrictOrdering());
        (await apoio.AtosAsync()).Should().ContainEquivalentOf(new AtoLido(cicloDois, 2, apoio.PublicacaoDoCicloUm));
    }

    private static async Task ConferirSoOCicloDoisPublicadoAsync(ProcessoComCicloNovoAberto apoio, Guid cicloDois)
    {
        (await apoio.AtosAsync()).Should().ContainEquivalentOf(new AtoLido(cicloDois, 2, apoio.PublicacaoDoCicloUm), "duas declarações antes do novo preliminar abrem um só ciclo");
        (await apoio.ItemAsync(apoio.PreliminarDaFase)).Should().BeEquivalentTo(
            new ItemPrevistoLido("PUBLICADO", 2, cicloDois, [apoio.PublicacaoDoCicloUm], false, "JA_PUBLICADO", null),
            static opcoes => opcoes.WithStrictOrdering().Excluding(static item => item.MensagemDoImpedimento));
    }

    /// <summary>Publica o preliminar do ciclo 1 e retifica declarando o ciclo novo, pelos comandos reais, até o ciclo 2 ficar aberto.</summary>
    private static async Task<ProcessoComCicloNovoAberto> ComCicloNovoAbertoAsync(CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        Guid publicacaoDoCicloUm = await processo.PublicarOItemAsync(processo.Itens.PreliminarDaFase);
        Result retificacao = await cenario.RetificarAsync(await processo.NovoDocumentoAsync(), declarandoOCicloNovo: true);
        retificacao.IsSuccess.Should().BeTrue(string.Join("; ", retificacao.Errors.Select(static erro => erro.Error.Code)));

        return ProcessoComCicloNovoAberto.Sobre(processo, publicacaoDoCicloUm);
    }

    private static async Task<Guid> AtoAceitoAsync(Task<HttpResponseMessage> publicacao)
    {
        using HttpResponseMessage resposta = await publicacao;
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());

        return (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("atoId").GetGuid();
    }

    /// <summary>Deixa a confirmação da segunda retificação retida, com a trava do processo, e devolve o processo do banco que a atende.</summary>
    private static async Task<(Task<Result> Retificacao, int PidDaConexao)> RetificarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        Guid documentoDaRetificacao = await cenario.Processo.NovoDocumentoAsync();
        cenario.RetencaoDaRetificacao.Armar(cenario.Processo.ProcessoId, ComportamentoNaConfirmacao.Reter, VersaoDaSegundaRetificacao);
        Task<Result> retificacao = cenario.RetificarAsync(documentoDaRetificacao, declarandoOCicloNovo: true, NumeroDaSegundaRetificacao);
        Task<ConteudoDaTransacaoDaRetificacao> retida = cenario.RetencaoDaRetificacao.AguardarObservadoAsync();
        await Task.WhenAny(retida, retificacao);
        retificacao.IsCompleted.Should().BeFalse("a retificação devia parar na confirmação");

        return (retificacao, (await retida).PidDaConexao);
    }

    /// <summary>Deixa a confirmação da publicação do preliminar do ciclo 2 retida, com a trava do processo, e devolve o processo do banco que a atende.</summary>
    private static async Task<(Task<HttpResponseMessage> Publicacao, int PidDaConexao)> PublicarSegurandoAConfirmacaoAsync(
        CenarioDaPublicacaoConcorrenteComARetificacao cenario)
    {
        ProcessoComResultadosPreliminares processo = cenario.Processo;
        Guid documentoDoItem = await processo.DocumentoDoItemAsync();
        IdentidadeDoItemDoEdital item = await processo.IdentidadeAsync(processo.Itens.PreliminarDaFase);
        cenario.RetencaoDaPublicacao.Armar(processo.ProcessoId, item.Chave, ciclo: 2);
        Task<HttpResponseMessage> publicacao = cenario.PublicarOItemAsync(processo.Itens.PreliminarDaFase, documentoDoItem);
        Task<int> retida = cenario.RetencaoDaPublicacao.AguardarRetidaAsync();
        await Task.WhenAny(retida, publicacao);
        publicacao.IsCompleted.Should().BeFalse("a publicação devia parar na confirmação");

        return (publicacao, await retida);
    }
}
