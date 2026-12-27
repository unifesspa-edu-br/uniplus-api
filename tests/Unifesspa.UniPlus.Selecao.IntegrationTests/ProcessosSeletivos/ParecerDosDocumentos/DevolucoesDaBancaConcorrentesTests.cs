namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Net;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static DisputaPelaRotaDeTeste;

/// <summary>A devolução disputando o mesmo cadastro com outra devolução, um parecer, uma redistribuição, um reenvio e uma publicação, que o parecer também disputa.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DevolucoesDaBancaConcorrentesTests(CascadingFixture fixture)
{
    private const string Motivo = "O documento precisa de outra conferência.";
    private const string NaoConcluida = "uniplus.selecao.avaliacao.nao_concluida";
    private const string PrecondicaoFalhou = "uniplus.selecao.avaliacao.precondicao_falhou";

    [Fact]
    public async Task Devolver_DuasVezesAoMesmoTempo_GravaUmaSoDevolucao()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using Disputa disputa = await DisputarAsync(fixture, cenario, cadastro,
            () => cenario.DevolverAsync(cadastro, Motivo, etag), () => cenario.DevolverAsync(cadastro, Motivo, etag));

        disputa.Primeira.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Primeira.Content.ReadAsStringAsync());
        disputa.Segunda.StatusCode.Should().Be(HttpStatusCode.Conflict, await disputa.Segunda.Content.ReadAsStringAsync());
        (await CodigosAsync(disputa.Segunda)).Should().Equal(NaoConcluida, PrecondicaoFalhou);
        (await cenario.DevolucoesAsync(cadastro)).Should().ContainSingle();
    }

    [Fact]
    public async Task Devolver_AntesDoParecerQueEsperava_RecusaOParecerPelaVersao()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using Disputa disputa = await DisputarAsync(fixture, cenario, cadastro,
            () => cenario.DevolverAsync(cadastro, Motivo, etag),
            () => cenario.RegistrarAsync(cadastro, cenario.CorpoIndeferido(cadastro, "Outro texto."), etag));

        disputa.Primeira.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Primeira.Content.ReadAsStringAsync());
        await ConferirRecusaAsync(disputa.Segunda, HttpStatusCode.PreconditionFailed, PrecondicaoFalhou);
        (await cenario.PareceresAsync(cadastro)).Should().Be(1);
    }

    [Fact]
    public async Task Devolver_DepoisDoParecerQueSubstituiuOAnterior_RecusaADevolucaoPelaVersao()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using Disputa disputa = await DisputarAsync(fixture, cenario, cadastro,
            () => cenario.RegistrarAsync(cadastro, cenario.CorpoIndeferido(cadastro, "Outro texto."), etag),
            () => cenario.DevolverAsync(cadastro, Motivo, etag));

        disputa.Primeira.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Primeira.Content.ReadAsStringAsync());
        await ConferirRecusaAsync(disputa.Segunda, HttpStatusCode.PreconditionFailed, PrecondicaoFalhou);
        (await cenario.DevolucoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Devolver_AntesDaRedistribuicaoQueEsperava_DevolveEDepoisPassaAPessoaEscolhida()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);
        DesignacaoNaBanca destino = await DestinoAsync(cenario);

        using Disputa disputa = await DisputarAsync(fixture, cenario, cadastro,
            () => cenario.DevolverAsync(cadastro, Motivo, etag), () => RedistribuirAsync(cenario, cadastro, destino));

        disputa.Primeira.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Primeira.Content.ReadAsStringAsync());
        disputa.Segunda.IsSuccessStatusCode.Should().BeTrue(await disputa.Segunda.Content.ReadAsStringAsync());
        (await cenario.DevolucoesAsync(cadastro)).Should().ContainSingle();
        (await cenario.Leitura.Cenario.CadastroAsync(cadastro.AvaliacaoId)).DesignacaoId.Should().Be(destino.Id);
    }

    [Fact]
    public async Task Devolver_DepoisDaRedistribuicaoRecusada_DevolveComAMesmaPessoa()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);
        DesignacaoNaBanca destino = await DestinoAsync(cenario);

        using Disputa disputa = await DisputarAsync(fixture, cenario, cadastro,
            () => RedistribuirAsync(cenario, cadastro, destino), () => cenario.DevolverAsync(cadastro, Motivo, etag));

        await ConferirRecusaAsync(disputa.Primeira, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.ja_concluida");
        disputa.Segunda.StatusCode.Should().Be(HttpStatusCode.Created, await disputa.Segunda.Content.ReadAsStringAsync());
        (await cenario.DevolucoesAsync(cadastro)).Should().ContainSingle();
        (await cenario.Leitura.Cenario.CadastroAsync(cadastro.AvaliacaoId)).DesignacaoId.Should().Be(cenario.Designacao.Id);
    }

    [Fact]
    public async Task Devolver_ReenvioGravadoEnquantoEsperaATrava_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.DuranteUmReenvioAsync(
            cadastro, () => cenario.DevolverAsync(cadastro, Motivo, etag));

        await ConferirRecusaAsync(resposta, HttpStatusCode.PreconditionFailed, PrecondicaoFalhou);
        (await cenario.DevolucoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Devolver_PublicacaoGravadaEnquantoEsperaATravaDoProcesso_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using HttpResponseMessage resposta = await DuranteUmaPublicacaoAsync(
            fixture, cenario.Leitura.Cenario.ProcessoId, () => cenario.DevolverAsync(cadastro, Motivo, etag));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        (await cenario.DevolucoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Registrar_PublicacaoGravadaEnquantoEsperaATravaDoProcesso_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ETagAsync(cadastro);

        using HttpResponseMessage resposta = await DuranteUmaPublicacaoAsync(fixture, cenario.Leitura.Cenario.ProcessoId,
            () => cenario.RegistrarAsync(cadastro, cenario.CorpoIndeferido(cadastro, "Parecer enviado durante a publicação."), etag));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    private static Task<DesignacaoNaBanca> DestinoAsync(ParecerPelaRotaDeTeste cenario) =>
        cenario.Leitura.Cenario.DesignarAsync(new PessoaDaBanca("emissor-do-destino", $"destino.ficticio.{Guid.NewGuid():N}"));

    private static Task<HttpResponseMessage> RedistribuirAsync(
        ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, DesignacaoNaBanca destino) =>
        cenario.Leitura.Pessoa.EnviarAsync(cenario.Leitura.Rota("atribuicoes"),
            new { avaliacaoIds = new[] { cadastro.AvaliacaoId }, designacaoId = destino.Id, justificativa = AtribuicaoPelaRotaDeTeste.Justificativa });
}
