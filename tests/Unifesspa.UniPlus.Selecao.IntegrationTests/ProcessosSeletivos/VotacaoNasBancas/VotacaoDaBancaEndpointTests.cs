namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>O voto, o encerramento, o parecer e a consulta da votação pela API.</summary>
[Collection(CascadingCollection.Name)]
public sealed class VotacaoDaBancaEndpointTests(CascadingFixture fixture)
{
    [Fact]
    public async Task Consultar_VotacaoAberta_NaoTrazAsObservacoesNemOResultado()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await ComDoisVotosAsync(banca);

        JsonElement aberta = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Vice, cadastro);

        LeituraPelaRotaDeTeste.Campos(aberta).Should().NotContain(["observacoes", "apuracao"]);
        LeituraPelaRotaDeTeste.Campos(aberta.GetProperty("lugares")[0]).Should().NotContain("votou");
        aberta.GetProperty("votosRegistrados").GetInt32().Should().Be(2);
    }

    [Fact]
    public async Task Abrir_BancaQueVota_NaoInformaOImpedimentoDoParecer()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();

        JsonElement aberto = await banca.Integrante.CorpoAsync(
            LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");

        LeituraPelaRotaDeTeste.Campos(aberto).Should().Contain("itens")
            .And.NotContain(["podeRegistrarParecer", "impedimentosDoParecer"]);
    }

    [Fact]
    public async Task Encerrar_ComMaioria_MostraOPlacarEAsObservacoesAQuemConduz()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await ComDoisVotosAsync(banca);

        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro);
        JsonElement decidida = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Vice, cadastro);

        await ConferirCriacaoAsync(encerramento, "encerramento-da-votacao");
        JsonElement apuracao = decidida.GetProperty("apuracao");
        apuracao.GetProperty("sentido").GetProperty("codigo").GetString().Should().Be("DESFAVORAVEL");
        (apuracao.GetProperty("favoraveis").GetInt32(), apuracao.GetProperty("desfavoraveis").GetInt32()).Should().Be((0, 2));
        decidida.GetProperty("observacoes").GetProperty("favoraveis").GetArrayLength().Should().Be(0);
        decidida.GetProperty("observacoes").GetProperty("desfavoraveis").EnumerateArray().Select(static item => item.GetString())
            .Should().Equal(VotacaoPelaRotaDeTeste.Observacao, VotacaoPelaRotaDeTeste.Observacao);
    }

    [Fact]
    public async Task RegistrarParecer_VotacaoDecidida_ConcluiOCadastro()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await ComDoisVotosAsync(banca);
        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro);
        string etag = await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro);

        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(banca.Presidencia, cadastro, etag);

        await ConferirCriacaoAsync(parecer, "parecer-da-votacao");
        parecer.Headers.ETag.Should().NotBeNull();
        (await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro))
            .GetProperty("situacao").GetProperty("codigo").GetString().Should().Be("CONCLUIDA");
    }

    [Fact]
    public async Task Votar_SemIfMatchOuComVersaoVelha_RecusaSemGravar()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();

        using HttpResponseMessage semVersao = await banca.VotarAsync(banca.Integrante, cadastro, etag: null);
        using HttpResponseMessage versaoVelha = await banca.VotarAsync(
            banca.Integrante, cadastro, RevisaoDoCadastro.ETagDe(0, [], null));

        await ConferirRecusaAsync(semVersao, HttpStatusCode.PreconditionRequired, "uniplus.selecao.avaliacao.precondicao_requerida");
        await ConferirRecusaAsync(versaoVelha, HttpStatusCode.PreconditionFailed, "uniplus.selecao.avaliacao.precondicao_falhou");
        (await banca.VotosAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Votar_MesmaChaveDeIdempotencia_DevolveOMesmoVotoEGravaUmaVez()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        string etag = await VotacaoPelaRotaDeTeste.ETagAsync(banca.Integrante, cadastro);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await banca.VotarAsync(banca.Integrante, cadastro, etag, chave: chave);
        using HttpResponseMessage segunda = await banca.VotarAsync(banca.Integrante, cadastro, etag, chave: chave);
        using HttpResponseMessage repetido = await banca.VotarAsync(banca.Integrante, cadastro, etag);

        (await AssuncaoPelaRotaDeTeste.CorpoAsync(segunda)).GetProperty("votoId").GetGuid()
            .Should().Be((await AssuncaoPelaRotaDeTeste.CorpoAsync(primeira)).GetProperty("votoId").GetGuid());
        await ConferirRecusaAsync(repetido, HttpStatusCode.Conflict, "uniplus.selecao.votacao.voto_repetido");
        (await banca.VotosAsync(cadastro)).Should().Be(1);
    }

    [Fact]
    public async Task EncerrarERegistrarParecer_AntesDosVotos_Recusam()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();

        using HttpResponseMessage encerramento = await banca.EncerrarAsync(banca.Presidencia, cadastro);
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));

        await ConferirRecusaAsync(encerramento, HttpStatusCode.UnprocessableEntity, "uniplus.selecao.votacao.faltam_votos");
        await ConferirRecusaAsync(parecer, HttpStatusCode.Conflict, "uniplus.selecao.votacao.em_curso");
    }

    [Fact]
    public async Task Consultar_QuemNaoCompoeABanca_RespondeComoProcessoInexistente()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        LeituraPelaRotaDeTeste deFora = new(fixture, new AssuncaoPelaRotaDeTeste(fixture, banca.Integrante.Cenario));

        using HttpResponseMessage resposta = await deFora.ObterAsync(
            $"{LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId)}/votacao");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound, await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Listar_VotacaoAberta_TrazAVotacaoDoCadastro()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);

        JsonElement lista = await banca.Integrante.CorpoAsync(LeituraPelaRotaDeTeste.Lista, "cadastro-da-banca");

        JsonElement votacao = lista.EnumerateArray().Single(item => item.GetProperty("avaliacaoId").GetGuid() == cadastro.AvaliacaoId)
            .GetProperty("votacao");
        (votacao.GetProperty("faltam").GetInt32(), votacao.GetProperty("euVotei").GetBoolean()).Should().Be((1, true));
    }

    private static async Task<CadastroEmVotacao> ComDoisVotosAsync(VotacaoPelaRotaDeTeste banca)
    {
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);
        await banca.VotarComSucessoAsync(banca.Presidencia, cadastro);
        return cadastro;
    }

    private static async Task ConferirCriacaoAsync(HttpResponseMessage resposta, string tipo)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Content.Headers.ContentType!.MediaType.Should().Be($"application/vnd.uniplus.{tipo}.v1+json");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode situacao, string codigo)
    {
        resposta.StatusCode.Should().Be(situacao, await resposta.Content.ReadAsStringAsync());
        // O 428 de If-Match ausente responde antes de o atributo de cache agir.
        if (situacao != HttpStatusCode.PreconditionRequired)
        {
            resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        }

        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be(codigo);
    }
}
