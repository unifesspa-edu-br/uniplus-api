namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

/// <summary>A devolução, pela API, de um cadastro decidido por votação.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DevolucaoDaVotacaoEndpointTests(CascadingFixture fixture)
{
    private const string PrecondicaoFalhou = "uniplus.selecao.avaliacao.precondicao_falhou";

    [Fact]
    public async Task Devolver_CadastroDecididoPorVotacao_VoltaAEmAnaliseComOETagDaConsultaSeguinte()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await ComParecerAsync(banca);
        (await AbertoAsync(banca, cadastro)).GetProperty("podeDevolver").GetBoolean().Should().BeTrue();

        using HttpResponseMessage resposta = await DevolverAsync(banca, cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        resposta.Headers.ETag!.Tag.Should().Be(await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        LeituraPelaRotaDeTeste.Campos(await AbertoAsync(banca, cadastro)).Should().Contain("ultimaDevolucao")
            .And.NotContain("parecerVigente");
    }

    [Fact]
    public async Task Devolver_CadastroDecididoPorVotacao_AbreNovaVotacaoQueDecideERecebeOutroParecer()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await ComParecerAsync(banca);
        using HttpResponseMessage devolvido = await DevolverAsync(banca, cadastro);
        devolvido.StatusCode.Should().Be(HttpStatusCode.Created, await devolvido.Content.ReadAsStringAsync());

        await ConferirNovaVotacaoAbertaAsync(banca, cadastro);
        await DecidirAsync(banca, cadastro, numero: 2);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro), numero: 2);

        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Devolver_VotacaoEncerradaSemParecer_AbreNovaVotacaoENaoAceitaParecerDaDevolvida()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await DecidirAsync(banca, cadastro, numero: 1);
        (await AbertoAsync(banca, cadastro)).GetProperty("podeDevolver").GetBoolean().Should().BeTrue();

        await DevolverComVersaoNovaAsync(banca, cadastro);

        await ConferirNovaVotacaoAbertaAsync(banca, cadastro);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(parecer, HttpStatusCode.Conflict, "uniplus.selecao.votacao.em_curso");
    }

    [Fact]
    public async Task Devolver_VotacaoEncerradaSemParecer_RecusaOsPedidosFeitosAntesDaDevolucao()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await DecidirAsync(banca, cadastro, numero: 1);
        string antiga = await DevolverComVersaoNovaAsync(banca, cadastro);

        await ConferirRecusasNaNovaVotacaoAbertaAsync(banca, cadastro, antiga);
        await DecidirAsync(banca, cadastro, numero: 2);
        await ConferirRecusasDepoisDaNovaVotacaoAsync(banca, cadastro, antiga);
    }

    [Fact]
    public async Task Devolver_VotacaoAberta_RecusaComoCadastroSemParecer()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();

        using HttpResponseMessage resposta = await DevolverAsync(banca, cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.Conflict, await resposta.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.avaliacao.nao_concluida");
    }

    /// <summary>Devolve, confere que o cadastro ganhou versão nova e entrega a anterior.</summary>
    private static async Task<string> DevolverComVersaoNovaAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro)
    {
        string antiga = await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro);
        using HttpResponseMessage resposta = await banca.DevolverAsync(banca.Presidencia, cadastro, antiga);
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Headers.ETag!.Tag.Should().NotBe(antiga)
            .And.Be(await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        return antiga;
    }

    // O voto e o parecer levam a versão lida; o encerramento não leva, e quem o recusa é o número.
    private static async Task ConferirRecusasNaNovaVotacaoAbertaAsync(
        VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro, string antiga)
    {
        using HttpResponseMessage voto = await banca.VotarAsync(banca.Integrante, cadastro, antiga, numero: 1);
        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro, numero: 1);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(banca.Presidencia, cadastro, antiga);

        (await DisputaPelaRotaDeTeste.CodigosAsync(voto)).Should()
            .BeEquivalentTo("uniplus.selecao.votacao.numero_encerrado", PrecondicaoFalhou);
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(
            encerramento, HttpStatusCode.Conflict, "uniplus.selecao.votacao.numero_encerrado");
        (await DisputaPelaRotaDeTeste.CodigosAsync(parecer)).Should()
            .BeEquivalentTo("uniplus.selecao.votacao.em_curso", PrecondicaoFalhou);
    }

    // A votação seguinte encerrada sem parecer pode ser devolvida; só a versão recusa o pedido feito para a anterior.
    private static async Task ConferirRecusasDepoisDaNovaVotacaoAsync(
        VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro, string antiga)
    {
        using HttpResponseMessage devolucao = await banca.DevolverAsync(banca.Presidencia, cadastro, antiga);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(banca.Presidencia, cadastro, antiga, numero: 2);

        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(devolucao, HttpStatusCode.PreconditionFailed, PrecondicaoFalhou);
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(parecer, HttpStatusCode.PreconditionFailed, PrecondicaoFalhou);
    }

    private static async Task ConferirNovaVotacaoAbertaAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro)
    {
        JsonElement aberta = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro);
        (aberta.GetProperty("numeroDaVotacao").GetInt32(), aberta.GetProperty("situacao").GetProperty("codigo").GetString(),
            aberta.GetProperty("votosRegistrados").GetInt32()).Should().Be((2, "ABERTA", 0));
        LeituraPelaRotaDeTeste.Campos(aberta).Should().NotContain("votacaoAnteriorSemDecisao");

        using HttpResponseMessage naAnterior = await banca.VotarAsync(
            banca.Integrante, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Integrante, cadastro));
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(naAnterior)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.votacao.numero_encerrado");
    }

    private static async Task<CadastroEmVotacao> ComParecerAsync(VotacaoPelaRotaDeTeste banca)
    {
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await DecidirAsync(banca, cadastro, numero: 1);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
        return cadastro;
    }

    private static async Task DecidirAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro, int numero)
    {
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro, numero);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro, numero);
        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro, numero);
        encerramento.StatusCode.Should().Be(HttpStatusCode.Created, await encerramento.Content.ReadAsStringAsync());
    }

    private static async Task<HttpResponseMessage> DevolverAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro) =>
        await banca.DevolverAsync(banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));

    private static Task<JsonElement> AbertoAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro) =>
        banca.Presidencia.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");
}
