namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.VotacaoNasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>A votação, a devolução e o encerramento na banca que a unidade cadastrou ao lado de uma banca do edital.</summary>
[Collection(CascadingCollection.Name)]
public sealed class VotacaoNaBancaCadastradaEndpointTests(CascadingFixture fixture)
{
    [Fact(DisplayName = "Quem é designado à banca cadastrada vê o cadastro encaminhado a ela e vota")]
    public async Task Votar_DesignadoACadastrada_VeOCadastroEVota()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarNaBancaCadastradaAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();

        JsonElement lista = await banca.Integrante.CorpoAsync(LeituraPelaRotaDeTeste.Lista, "cadastro-da-banca");
        await banca.VotarComSucessoAsync(banca.Integrante, cadastro);

        lista.EnumerateArray().Select(static item => item.GetProperty("avaliacaoId").GetGuid()).Should().Equal(cadastro.AvaliacaoId);
        (await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro))
            .GetProperty("votosRegistrados").GetInt32().Should().Be(1);
    }

    [Fact(DisplayName = "Quem é designado só à banca do edital não vê nem vota no cadastro da banca cadastrada")]
    public async Task Votar_DesignadoSoAoEdital_NaoVeNemVota()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarNaBancaCadastradaAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        LeituraPelaRotaDeTeste doEdital = await PresidenciaDoEditalAsync(banca);
        string etag = await VotacaoPelaRotaDeTeste.ETagAsync(banca.Integrante, cadastro);

        JsonElement lista = await doEdital.CorpoAsync(LeituraPelaRotaDeTeste.Lista, "cadastro-da-banca");

        lista.GetArrayLength().Should().Be(0);
        await ConferirForaDoAlcanceAsync(banca, doEdital, cadastro, etag);
        await ConferirForaDoAlcanceAsync(banca, doEdital.NaBancaDe(banca.Integrante.Cenario), cadastro, etag);
        (await banca.VotosAsync(cadastro)).Should().Be(0);
    }

    [Fact(DisplayName = "Quem conduz a banca cadastrada devolve o cadastro da votação, que volta a ser votado")]
    public async Task Devolver_PresidenciaDaCadastrada_AbreNovaVotacao()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarNaBancaCadastradaAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.DecidirAsync(cadastro);

        using HttpResponseMessage resposta = await banca.DevolverAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        JsonElement aberta = await VotacaoPelaRotaDeTeste.ConsultarAsync(banca.Integrante, cadastro);
        (aberta.GetProperty("numeroDaVotacao").GetInt32(), aberta.GetProperty("votosRegistrados").GetInt32()).Should().Be((2, 0));
    }

    [Fact(DisplayName = "Quem não conduz a banca cadastrada não devolve o cadastro dela, mesmo conduzindo a banca do edital")]
    public async Task Devolver_QuemNaoConduzACadastrada_NaoDevolve()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarNaBancaCadastradaAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        await banca.DecidirAsync(cadastro);
        LeituraPelaRotaDeTeste doEdital = await PresidenciaDoEditalAsync(banca);
        string etag = await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro);

        using HttpResponseMessage daIntegrante = await banca.DevolverAsync(banca.Integrante, cadastro, etag);
        using HttpResponseMessage peloEdital = await banca.DevolverAsync(doEdital, cadastro, etag);
        using HttpResponseMessage naCadastrada = await banca.DevolverAsync(doEdital.NaBancaDe(banca.Integrante.Cenario), cadastro, etag);

        HttpStatusCode[] respostas = [daIntegrante.StatusCode, peloEdital.StatusCode, naCadastrada.StatusCode];
        respostas.Should().OnlyContain(static status => status == HttpStatusCode.NotFound);
        (await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro)).Should().Be(etag);
    }

    [Fact(DisplayName = "A banca cadastrada que vota só se encerra depois do parecer final do cadastro")]
    public async Task Encerrar_AntesEDepoisDoParecerFinal_SoEncerraDepois()
    {
        await using VotacaoPelaRotaDeTeste banca = await VotacaoPelaRotaDeTeste.CriarNaBancaCadastradaAsync(fixture);
        CadastroEmVotacao cadastro = await banca.NovoCadastroAsync();
        AssuncaoPelaRotaDeTeste daUnidade = await QuemEncerraAsync(banca);

        await ConferirPendenciaAsync(daUnidade);
        await banca.DecidirAsync(cadastro);
        await ConferirPendenciaAsync(daUnidade);
        await RegistrarParecerFinalAsync(banca, cadastro);
        using HttpResponseMessage encerramento = await EncerrarBancaAsync(daUnidade);

        encerramento.StatusCode.Should().Be(HttpStatusCode.NoContent, await encerramento.Content.ReadAsStringAsync());
    }

    private async Task<LeituraPelaRotaDeTeste> PresidenciaDoEditalAsync(VotacaoPelaRotaDeTeste banca)
    {
        LeituraPelaRotaDeTeste pessoa = new(fixture, new AssuncaoPelaRotaDeTeste(fixture, banca.BancaDoEdital));
        await pessoa.HabilitarAsync(FuncaoNaBanca.Presidencia);
        return pessoa;
    }

    // A abertura do cadastro, a consulta da votação e o voto respondem como o que não existe.
    private static async Task ConferirForaDoAlcanceAsync(
        VotacaoPelaRotaDeTeste banca, LeituraPelaRotaDeTeste quem, CadastroEmVotacao cadastro, string etag)
    {
        using HttpResponseMessage aberto = await quem.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId));
        using HttpResponseMessage votacao = await quem.ObterAsync($"{LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId)}/votacao");
        using HttpResponseMessage voto = await banca.VotarAsync(quem, cadastro, etag);

        HttpStatusCode[] respostas = [aberto.StatusCode, votacao.StatusCode, voto.StatusCode];
        respostas.Should().OnlyContain(static status => status == HttpStatusCode.NotFound);
    }

    private async Task<AssuncaoPelaRotaDeTeste> QuemEncerraAsync(VotacaoPelaRotaDeTeste banca)
    {
        AssuncaoPelaRotaDeTeste pessoa = new(fixture, banca.Integrante.Cenario);
        await pessoa.ConcederAsync(PermissaoSelecao.BancasDesignar.Codigo);
        return pessoa;
    }

    private static Task<HttpResponseMessage> EncerrarBancaAsync(AssuncaoPelaRotaDeTeste quem) => quem.EnviarAsync(
        LeituraPelaRotaDeTeste.RotaDe(quem.Cenario.ProcessoId, quem.Cenario.Banca.FaseId, quem.Cenario.Banca.EtapaId!.Value,
            quem.Cenario.Banca.BancaId, "encerramento"),
        corpo: null);

    private static async Task ConferirPendenciaAsync(AssuncaoPelaRotaDeTeste quem)
    {
        using HttpResponseMessage resposta = await EncerrarBancaAsync(quem);
        EncerramentoDaBancaNoHostTests.ConferirPendencia(resposta.StatusCode, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task RegistrarParecerFinalAsync(VotacaoPelaRotaDeTeste banca, CadastroEmVotacao cadastro)
    {
        using HttpResponseMessage parecer = await banca.RegistrarParecerAsync(
            banca.Presidencia, cadastro, await VotacaoPelaRotaDeTeste.ETagAsync(banca.Presidencia, cadastro));
        parecer.StatusCode.Should().Be(HttpStatusCode.Created, await parecer.Content.ReadAsStringAsync());
    }
}
