namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>O registro do parecer da banca pela API.</summary>
[Collection(CascadingCollection.Name)]
public sealed class PareceresDaBancaEndpointTests(CascadingFixture fixture)
{
    private const string Explicacao = "O documento exigido não foi apresentado.";
    private const string InscricaoCancelada = "uniplus.selecao.inscricao.inscricao_cancelada";

    [Fact]
    public async Task Registrar_CadastroComigo_ConcluiEPassaAAparecerNaConsulta()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);

        using HttpResponseMessage resposta = await cenario.RegistrarAsync(
            cadastro, cenario.CorpoIndeferido(cadastro, Explicacao), await cenario.ETagAsync(cadastro));

        await ConferirRegistroAsync(resposta, await cenario.ETagAsync(cadastro));
        (await cenario.PareceresAsync(cadastro)).Should().Be(1);
        await ConferirParecerVigenteAsync(cenario, cadastro);
    }

    [Fact]
    public async Task Registrar_InscricaoEConvocacaoEnviadas_GravaOsComprovantesDosDoisEnvios()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        Guid daInscricao = await cenario.EnviarAInscricaoAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.RegistrarAsync(
            cadastro, cenario.CorpoIndeferido(cadastro, Explicacao), await cenario.ETagAsync(cadastro));

        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        (await cenario.ComprovantesConferidosAsync(cadastro)).Should().BeEquivalentTo([cadastro.ComprovanteId, daInscricao]);
    }

    [Fact]
    public async Task Registrar_SemIfMatchOuComVersaoVelha_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);

        using HttpResponseMessage semVersao = await cenario.RegistrarAsync(cadastro, corpo, etag: null);
        using HttpResponseMessage versaoVelha = await cenario.RegistrarAsync(
            cadastro, corpo, RevisaoDoCadastro.ETagDe(0, [cadastro.ComprovanteId], null));

        await ConferirRecusaAsync(semVersao, HttpStatusCode.PreconditionRequired, "uniplus.selecao.avaliacao.precondicao_requerida");
        await ConferirRecusaAsync(versaoVelha, HttpStatusCode.PreconditionFailed, "uniplus.selecao.avaliacao.precondicao_falhou");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_EnvioAindaAberto_AConsultaEORegistroRecusamSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao, fimDoEnvio: DateTimeOffset.UtcNow.AddDays(3));

        using HttpResponseMessage consulta = await cenario.Leitura.ObterAsync(LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId));
        using HttpResponseMessage arquivo = await cenario.Leitura.ObterAsync(
            ArquivosDoCadastroDeTeste.Caminho(cadastro.AvaliacaoId, Guid.CreateVersion7()));
        using HttpResponseMessage resposta = await cenario.RegistrarAsync(
            cadastro, cenario.CorpoIndeferido(cadastro, Explicacao), await cenario.ETagCalculadoAsync(cadastro));

        await ConferirRecusaAsync(consulta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.envio_em_andamento");
        await ConferirRecusaAsync(arquivo, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.envio_em_andamento");
        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.envio_em_andamento");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_ReenvioGravadoEnquantoEsperaATrava_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);

        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);
        string etag = await cenario.ETagAsync(cadastro);

        using HttpResponseMessage resposta = await cenario.DuranteUmReenvioAsync(
            cadastro, () => cenario.RegistrarAsync(cadastro, corpo, etag));

        await ConferirRecusaAsync(resposta, HttpStatusCode.PreconditionFailed, "uniplus.selecao.avaliacao.precondicao_falhou");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_ReenvioDuranteOPreparo_TerminaSemEsperarEOParecerRecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);
        string chave = Guid.NewGuid().ToString();

        (HttpResponseMessage resposta, CadastroParaParecer reenviado) = await RegistrarComReenvioDuranteOPreparoAsync(cenario, cadastro, corpo, chave);
        using HttpResponseMessage recusado = resposta;
        await ConferirRecusaAsync(recusado, HttpStatusCode.PreconditionFailed, "uniplus.selecao.avaliacao.precondicao_falhou");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);

        using HttpResponseMessage registrado = await cenario.RegistrarAsync(reenviado, corpo, await cenario.ETagAsync(reenviado), chave);
        registrado.StatusCode.Should().Be(HttpStatusCode.Created, await registrado.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Registrar_CadastroComOutraPessoa_RecusaSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(await cenario.Leitura.DesignarOutraAsync());

        using HttpResponseMessage resposta = await cenario.RegistrarAsync(
            cadastro, cenario.CorpoIndeferido(cadastro, Explicacao), await cenario.ETagCalculadoAsync(cadastro));

        await ConferirRecusaAsync(resposta, HttpStatusCode.Conflict, "uniplus.selecao.avaliacao.nao_atribuida_a_voce");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_InscricaoCancelada_AConsultaAvisaEORegistroRecusa()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string etag = await cenario.ETagAsync(cadastro);
        await CancelarInscricaoAsync(cenario, cadastro);

        JsonElement aberto = await cenario.Leitura.CorpoAsync(
            LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");
        using HttpResponseMessage resposta = await cenario.RegistrarAsync(cadastro, cenario.CorpoIndeferido(cadastro, Explicacao), etag);

        aberto.GetProperty("impedimentosDoParecer").EnumerateArray().Select(static item => item.GetProperty("codigo").GetString())
            .Should().Equal(InscricaoCancelada);
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await resposta.Content.ReadAsStringAsync()).Should().Contain(InscricaoCancelada);
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_ConteudoInvalido_DevolveTodasAsRecusas()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);

        using HttpResponseMessage resposta = await cenario.RegistrarAsync(
            cadastro, CorpoInvalido(cenario, cadastro), await cenario.ETagAsync(cadastro));

        await ConferirRecusasDoConteudoAsync(resposta);
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    [Fact]
    public async Task Registrar_MesmoParecer_SoEAceitoDeNovoDepoisDeUmEnvioNovo()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);
        await RegistrarComSucessoAsync(cenario, cadastro, corpo);

        using HttpResponseMessage repetido = await cenario.RegistrarAsync(cadastro, corpo, await cenario.ETagAsync(cadastro));
        await ConferirRecusaAsync(repetido, HttpStatusCode.Conflict, "uniplus.selecao.parecer_da_banca.repetido");
        CadastroParaParecer reenviado = await cenario.ReenviarAsync(cadastro);
        await RegistrarComSucessoAsync(cenario, reenviado, corpo);

        IReadOnlyList<IReadOnlyList<Guid>> comprovantes = await cenario.ComprovantesPorParecerAsync(cadastro);
        comprovantes.Should().HaveCount(2);
        comprovantes[0].Should().NotContain(reenviado.ComprovanteId);
        comprovantes[1].Should().Contain(reenviado.ComprovanteId);
    }

    [Fact]
    public async Task Registrar_MesmaChaveDuasVezes_RepeteARespostaEGravaUmSoParecer()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        object corpo = cenario.CorpoIndeferido(cadastro, Explicacao);
        string etag = await cenario.ETagAsync(cadastro);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage primeira = await cenario.RegistrarAsync(cadastro, corpo, etag, chave);
        using HttpResponseMessage segunda = await cenario.RegistrarAsync(cadastro, corpo, etag, chave);

        await ConferirRepeticaoAsync(primeira, segunda);
        (await cenario.PareceresAsync(cadastro)).Should().Be(1);
    }

    [Fact]
    public async Task Registrar_MilItensDoEdital_GravaEDevolveTodosNaOrdem()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string[] itens = [.. Enumerable.Range(1, 1_000).Select(static numero => $"9.{numero}")];

        await RegistrarComSucessoAsync(cenario, cadastro, CorpoComItensDoEdital(cenario, cadastro, itens));

        (await ItensDoEditalLidosAsync(cenario, cadastro)).Should().Equal(itens);
    }

    [Fact]
    public async Task Registrar_CorpoAcimaDoLimite_RecusaComOCodigoDoLimiteSemGravar()
    {
        await using ParecerPelaRotaDeTeste cenario = await ParecerPelaRotaDeTeste.CriarAsync(fixture);
        CadastroParaParecer cadastro = await cenario.NovoCadastroAsync(cenario.Designacao);
        string itens = string.Join(',', Enumerable.Repeat("\"9.1\"", 400_000));
        string corpo = $$"""{"itens":[{"itemId":"{{cadastro.ItemId}}","resultado":"NAO_ACEITO","itensDoEdital":[{{itens}}]}],"marcacoes":[]}""";

        using HttpResponseMessage resposta = await cenario.RegistrarTextoAsync(cadastro, corpo, await cenario.ETagAsync(cadastro));

        await ConferirRecusaAsync(resposta, HttpStatusCode.RequestEntityTooLarge, "uniplus.requisicao.corpo_acima_do_limite");
        (await cenario.PareceresAsync(cadastro)).Should().Be(0);
    }

    private static object CorpoComItensDoEdital(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, string[] itensDoEdital) => new
    {
        itens = new[]
        {
            new { itemId = cadastro.ItemId, resultado = "NAO_ACEITO", motivoId = cenario.MotivoDesfavoravel, texto = Explicacao, itensDoEdital },
        },
        marcacoes = Array.Empty<object>(),
    };

    private static async Task<IEnumerable<string?>> ItensDoEditalLidosAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro)
    {
        JsonElement aberto = await cenario.Leitura.CorpoAsync(
            LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");
        return aberto.GetProperty("parecerVigente").GetProperty("itens")[0].GetProperty("itensDoEdital")
            .EnumerateArray().Select(static item => item.GetString());
    }

    private static async Task RegistrarComSucessoAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, object corpo)
    {
        using HttpResponseMessage resposta = await cenario.RegistrarAsync(cadastro, corpo, await cenario.ETagAsync(cadastro));
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    /// <summary>A pessoa candidata reenvia enquanto o registro do parecer está retido no preparo.</summary>
    private async Task<(HttpResponseMessage Resposta, CadastroParaParecer Reenviado)> RegistrarComReenvioDuranteOPreparoAsync(
        ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro, object corpo, string chave)
    {
        await using HostComPreparoRetido retido = new(fixture);
        Task<HttpResponseMessage> registro = cenario.RegistrarAsync(cadastro, corpo, await cenario.ETagAsync(cadastro), chave, retido.Host);
        await retido.AguardarOPreparoAsync();
        CadastroParaParecer reenviado = await cenario.ReenviarAsync(cadastro);
        retido.Liberar();
        return (await registro, reenviado);
    }

    private static async Task CancelarInscricaoAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro)
    {
        int canceladas = await cenario.Leitura.Cenario.Designacoes.Contexto.Set<InscricaoRecord>()
            .Where(inscricao => inscricao.Id == cadastro.InscricaoId)
            .ExecuteUpdateAsync(alteracao => alteracao
                .SetProperty(inscricao => inscricao.Situacao, SituacaoInscricao.Cancelada)
                .SetProperty(inscricao => inscricao.CanceladaEm, DateTimeOffset.UtcNow)
                .SetProperty(inscricao => inscricao.CanceladaPor, "conta-ficticia-do-titular"));
        canceladas.Should().Be(1);
    }

    private static object CorpoInvalido(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro) => new
    {
        itens = new object[]
        {
            new { itemId = cadastro.ItemId, resultado = "NAO_ACEITO", motivoId = cenario.MotivoFavoravel },
            new { itemId = Guid.CreateVersion7(), resultado = "ACEITO" },
        },
        motivoFavoravelId = cenario.MotivoFavoravel,
        textoDoAceite = "Documentos conferidos.",
        marcacoes = new[] { new { chave = "item_inexistente", resposta = "ATENDIDO" } },
    };

    private static async Task ConferirRegistroAsync(HttpResponseMessage resposta, string etagDoCadastro)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        resposta.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.uniplus.parecer-da-banca.v1+json");
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
        resposta.Headers.ETag!.Tag.Should().Be(etagDoCadastro);
        JsonElement corpo = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        corpo.GetProperty("situacao").GetString().Should().Be("CONCLUIDA");
        corpo.GetProperty("numero").GetInt32().Should().Be(1);
    }

    private static async Task ConferirParecerVigenteAsync(ParecerPelaRotaDeTeste cenario, CadastroParaParecer cadastro)
    {
        JsonElement aberto = await cenario.Leitura.CorpoAsync(
            LeituraPelaRotaDeTeste.Cadastro(cadastro.AvaliacaoId), "cadastro-da-banca-aberto");
        JsonElement parecer = aberto.GetProperty("parecerVigente");
        parecer.GetProperty("resultado").GetString().Should().Be("INDEFERIDA");
        JsonElement item = parecer.GetProperty("itens").EnumerateArray().Should().ContainSingle().Subject;
        item.GetProperty("itemId").GetGuid().Should().Be(cadastro.ItemId);
        item.GetProperty("motivoId").GetGuid().Should().Be(cenario.MotivoDesfavoravel);
        item.GetProperty("texto").GetString().Should().Be(Explicacao);
    }

    private static async Task ConferirRecusaAsync(HttpResponseMessage resposta, HttpStatusCode situacao, string codigo)
    {
        resposta.StatusCode.Should().Be(situacao, await resposta.Content.ReadAsStringAsync());
        (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("code").GetString().Should().Be(codigo);
    }

    private static async Task ConferirRecusasDoConteudoAsync(HttpResponseMessage resposta)
    {
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        JsonElement problema = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        problema.GetProperty("code").GetString().Should().Be("uniplus.selecao.parecer_da_banca.item_desconhecido");
        problema.GetProperty("errors").EnumerateArray()
            .Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))
            .Should().Equal(
                ("itens[1].itemId", "uniplus.selecao.parecer_da_banca.item_desconhecido"),
                ("itens[0].motivoId", "uniplus.selecao.parecer_da_banca.motivo_invalido"),
                ("itens[0].texto", "uniplus.validacao.obrigatorio"),
                ("motivoFavoravelId", "uniplus.selecao.parecer_da_banca.aceite_com_exigencia_nao_atendida"),
                ("textoDoAceite", "uniplus.selecao.parecer_da_banca.aceite_com_exigencia_nao_atendida"),
                ("marcacoes[0].chave", "uniplus.selecao.conferencia_da_banca.marcacao_nao_se_aplica"));
    }

    private static async Task ConferirRepeticaoAsync(HttpResponseMessage primeira, HttpResponseMessage segunda)
    {
        primeira.StatusCode.Should().Be(HttpStatusCode.Created, await primeira.Content.ReadAsStringAsync());
        segunda.StatusCode.Should().Be(HttpStatusCode.Created, await segunda.Content.ReadAsStringAsync());
        segunda.Headers.Contains("Idempotency-Replayed").Should().BeTrue();
        segunda.Headers.ETag.Should().Be(primeira.Headers.ETag);
        (await segunda.Content.ReadAsStringAsync()).Should().Be(await primeira.Content.ReadAsStringAsync());
    }
}
