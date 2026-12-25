namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static DisputaPelaRotaDeTeste;

/// <summary>A devolução, pela API, de um cadastro com parecer para nova análise.</summary>
[Collection(CascadingCollection.Name)]
public sealed class DevolucoesDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Motivo = "O documento precisa de outra conferência.";

    [Theory]
    [InlineData(FuncaoNaBanca.Presidencia)]
    [InlineData(FuncaoNaBanca.VicePresidencia)]
    public async Task Devolver_QuemConduzABanca_VoltaAEmAnaliseComOETagDaConsultaSeguinte(FuncaoNaBanca funcao)
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, funcao);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.DevolverAsync(cadastro, Motivo, etag);

        await ConferirDevolucaoAsync(resposta, await cenario.ETagAsync(cadastro));
        await ConferirEmAnaliseAsync(cenario, cadastro);
        DevolucaoDaAvaliacao gravada = (await cenario.DevolucoesAsync(cadastro)).Should().ContainSingle().Subject;
        Encoding.UTF8.GetString(gravada.Justificativa.ParaBytes()).Should().NotContain(Motivo);
    }

    [Fact]
    public async Task Devolver_LimiteDeQuemAvaliaJaCheio_AceitaEOCadastroVoltaAContar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia, limite: 1);
        CadastroParaParecer concluido = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(concluido);
        await cenario.NovoCadastroAsync(cenario.Designacao);
        (await cenario.EmAnaliseAsync(cenario.Designacao)).Should().Be(1);

        using HttpResponseMessage resposta = await cenario.DevolverAsync(concluido, Motivo, etag);

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await cenario.EmAnaliseAsync(cenario.Designacao)).Should().Be(2);
    }

    [Fact]
    public async Task Devolver_IntegranteComAsPermissoes_RespondeComoProcessoInexistenteSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.DevolverAsync(cadastro, Motivo, etag);

        await ConferirRecusaAsync(resposta, HttpStatusCode.NotFound, "uniplus.selecao.processo_seletivo.nao_encontrado");
        (await cenario.DevolucoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Devolver_CadastroSemParecerComVersaoVelhaESemJustificativa_DevolveTodasAsRecusas()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);

        using HttpResponseMessage resposta = await cenario.DevolverAsync(
            cadastro, " ", RevisaoDoCadastro.ETagDe(0, [cadastro.ComprovanteId], null));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.nao_concluida");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await CodigosAsync(resposta)).Should().Equal("uniplus.selecao.avaliacao.nao_concluida",
            "uniplus.selecao.avaliacao.precondicao_falhou", "uniplus.selecao.avaliacao.justificativa_invalida");
    }

    [Fact]
    public async Task Devolver_SemIfMatch_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        await cenario.ConcluirAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.DevolverAsync(cadastro, Motivo, etag: null);

        await ConferirRecusaAsync(resposta, HttpStatusCode.PreconditionRequired, "uniplus.selecao.avaliacao.precondicao_requerida");
        (await cenario.DevolucoesAsync(cadastro)).Should().BeEmpty();
    }

    [Fact]
    public async Task Devolver_MesmaChaveDeNovo_RepeteARespostaEGravaUmaSoDevolucao()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await cenario.DevolverAsync(cadastro, Motivo, etag, chave);
        using HttpResponseMessage segunda = await cenario.DevolverAsync(cadastro, Motivo, etag, chave);

        segunda.StatusCode.Should().Be(HttpStatusCode.Created, await segunda.Content.ReadAsStringAsync());
        segunda.Headers.ETag.Should().Be(primeira.Headers.ETag);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
        (await cenario.DevolucoesAsync(cadastro)).Should().ContainSingle();
    }

    [Fact]
    public async Task Devolver_DepoisOMesmoParecerDeNovo_GravaODeNumeroDois()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);
        using HttpResponseMessage devolvido = await cenario.DevolverAsync(cadastro, Motivo, etag);
        devolvido.StatusCode.Should().Be(HttpStatusCode.Created, await devolvido.Content.ReadAsStringAsync());

        await cenario.ConcluirAsync(cadastro);

        (await cenario.NumerosDosPareceresAsync(cadastro)).Should().Equal(1, 2);
    }

    [Fact]
    public async Task Consultar_CadastroDevolvido_MostraADevolucaoMaisRecenteAteONovoParecer()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        await DevolverAsync(cenario, cadastro, "Primeiro motivo.");
        await DevolverAsync(cenario, cadastro, Motivo);

        JsonElement devolucao = (await AbertoAsync(cenario, cadastro)).GetProperty("ultimaDevolucao");
        await cenario.ConcluirAsync(cadastro);

        devolucao.GetProperty("justificativa").GetString().Should().Be(Motivo);
        devolucao.GetProperty("devolvidaPor").GetProperty("designacaoId").GetGuid().Should().Be(cenario.Designacao.Id);
        (await AbertoAsync(cenario, cadastro)).TryGetProperty("ultimaDevolucao", out _).Should().BeFalse();
    }

    [Fact]
    public async Task Devolver_ResultadoPublicadoSemChamada_RecusaADevolucaoEOParecerEAvisaNaConsulta()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture, FuncaoNaBanca.Presidencia);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ConcluirAsync(cadastro);
        await ConferirQuePodeDevolverAsync(cenario, cadastro);
        await PublicarSemChamadaAsync(fixture, cenario.Leitura.Cenario.ProcessoId);

        using HttpResponseMessage devolucao = await cenario.DevolverAsync(cadastro, Motivo, etag);
        using HttpResponseMessage parecer = await cenario.RegistrarAsync(cadastro, cenario.CorpoIndeferido(cadastro, "Outro texto."), etag);

        await ConferirRecusaAsync(devolucao, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        await ConferirRecusaAsync(parecer, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.resultado_publicado");
        await ConferirImpedimentosAsync(cenario, cadastro, "uniplus.selecao.avaliacao.resultado_publicado");
    }

    private static async Task ConferirDevolucaoAsync(HttpResponseMessage resposta, string etagDoCadastro)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.devolucao-da-avaliacao.v1+json");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Headers.ETag!.Tag.Should().Be(etagDoCadastro);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        LeituraPelaRotaDeTeste.Campos(corpo).Should().Equal("avaliacaoId", "devolucaoId", "devolvidaEm", "situacao");
        corpo.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
    }

    private static async Task DevolverAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, string motivo)
    {
        using HttpResponseMessage resposta = await cenario.DevolverAsync(cadastro, motivo, await cenario.ConcluirAsync(cadastro));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static Task<JsonElement> AbertoAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro) =>
        cenario.Leitura.CorpoAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");

    private static async Task ConferirEmAnaliseAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro)
    {
        JsonElement aberto = await AbertoAsync(cenario, cadastro);
        aberto.GetProperty("situacao").GetString().Should().Be("EM_ANALISE");
        aberto.TryGetProperty("parecerVigente", out _).Should().BeFalse();
        (await cenario.EmAnaliseAsync(cenario.Designacao)).Should().Be(1);
    }

    private static async Task ConferirImpedimentosAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, string codigo)
    {
        JsonElement aberto = await AbertoAsync(cenario, cadastro);
        Codigos(aberto, "impedimentosDoParecer").Should().Contain(codigo);
        Codigos(aberto, "impedimentosDaDevolucao").Should().Equal(codigo);
        aberto.GetProperty("podeDevolver").GetBoolean().Should().BeFalse();
    }

    private static IEnumerable<string?> Codigos(JsonElement aberto, string lista) =>
        aberto.GetProperty(lista).EnumerateArray().Select(static impedimento => impedimento.GetProperty("codigo").GetString());

    private static async Task ConferirQuePodeDevolverAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro)
    {
        JsonElement aberto = await AbertoAsync(cenario, cadastro);
        aberto.GetProperty("podeDevolver").GetBoolean().Should().BeTrue();
        aberto.GetProperty("impedimentosDaDevolucao").GetArrayLength().Should().Be(0);
    }
}
