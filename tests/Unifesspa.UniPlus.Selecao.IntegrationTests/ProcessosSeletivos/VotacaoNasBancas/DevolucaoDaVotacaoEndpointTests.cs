namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>A devolução, pela API, de um cadastro decidido por votação.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DevolucaoDaVotacaoEndpointTests(CascadingFixture fixture)
{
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

    // Sem parecer, a linha do cadastro não muda e o ETag é o mesmo.
    [Fact]
    public async Task Devolver_VotacaoEncerradaSemParecer_AbreNovaVotacaoENaoAceitaParecerDaDevolvida()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await DecidirAsync(banca, cadastro, numero: 1);
        (await AbertoAsync(banca, cadastro)).GetProperty("podeDevolver").GetBoolean().Should().BeTrue();

        using HttpResponseMessage resposta = await DevolverAsync(banca, cadastro);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        await ConferirNovaVotacaoAbertaAsync(banca, cadastro);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(parecer)).GetProperty("code").GetString()
            .Should().Be("uniplus.selecao.votacao.em_curso");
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
