namespace Unifesspa.UniPlus.Host.IntegrationTests.Perfis;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Host.IntegrationTests.Instalacao;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Assertions;

/// <summary>
/// A concessão de cada decisão da revisão das concessões, no envio da gestão de acessos e na etapa da proteção de dados: a
/// decisão sem concessão, omitida ou nula, é recusada como obrigatória na posição dela, junto das demais recusas da lista; a
/// concessão informada que não é do perfil segue "decisões inválidas".
/// </summary>
[Collection(MonolitoDaInstalacaoCollection.Name)]
public sealed class ConcessaoObrigatoriaNasDecisoesDaRevisaoNoHostTests : RevisaoDasConcessoesNoHostTestBase
{
    private const string DecisoesInvalidas = "uniplus.autorizacao.revisao_das_concessoes.decisoes_invalidas";

    public ConcessaoObrigatoriaNasDecisoesDaRevisaoNoHostTests(MonolitoDaInstalacaoFixture fixture, HostDaRevisaoDasConcessoes hostDaClasse)
        : base(fixture, hostDaClasse)
    {
    }

    [Theory(DisplayName = "Envio da gestão com decisão sem concessão, omitida ou nula, é recusado como obrigatório na posição dela")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnvioDaGestao_ConcessaoAusente_RecusaObrigatorio(bool omitida)
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient gestao = await GestaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            gestao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/decisoes"), new { decisoes = new[] { DecisaoSemConcessao(omitida) } });

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "decisoes[0].concessaoId");
        (await SituacaoDeTodasAsync(gestao, cenario)).Should().OnlyContain(situacao => situacao == "AGUARDANDO_DECISOES");
    }

    [Fact(DisplayName = "Envio da gestão com duas decisões sem concessão devolve uma recusa para cada posição")]
    public async Task EnvioDaGestao_VariasConcessoesAusentes_RecusaCadaPosicao()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient gestao = await GestaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            gestao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/decisoes"),
            new { decisoes = new[] { DecisaoSemConcessao(true), Decisao(cenario.Concessoes[Leandro], "MIGRAR"), DecisaoSemConcessao(false) } });

        await RecusaDeCampoObrigatorioNoDominio.ConferirCamposAsync(resposta, "decisoes[0].concessaoId", "decisoes[2].concessaoId");
    }

    [Fact(DisplayName = "Envio da gestão com decisão sem concessão e outra com decisão inválida devolve as duas recusas juntas")]
    public async Task EnvioDaGestao_ConcessaoAusenteEDecisaoInvalida_Acumula()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient gestao = await GestaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            gestao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/decisoes"),
            new { decisoes = new[] { DecisaoSemConcessao(true), Decisao(cenario.Concessoes[Leandro], "TALVEZ") } });

        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("decisoes[0].concessaoId").And.Contain(RecusaDeCampoObrigatorioNoDominio.Code).And.Contain(DecisoesInvalidas);
    }

    [Fact(DisplayName = "Envio da gestão com a decisão inválida no próprio item sem concessão devolve as duas recusas juntas")]
    public async Task EnvioDaGestao_ConcessaoAusenteEDecisaoInvalidaNoMesmoItem_Acumula()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient gestao = await GestaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            gestao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/decisoes"), new { decisoes = new[] { DecisaoSemConcessao(true, "TALVEZ") } });

        await ConferirConcessaoObrigatoriaEDecisaoInvalidaAsync(resposta);
    }

    [Fact(DisplayName = "Etapa da proteção de dados com a decisão inválida no próprio item sem concessão devolve as duas recusas juntas")]
    public async Task EtapaDaProtecao_ConcessaoAusenteEDecisaoInvalidaNoMesmoItem_Acumula()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient protecao = await ProtecaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            protecao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/protecao-de-dados"), new { decisoes = new[] { DecisaoSemConcessao(false, "TALVEZ") } });

        await ConferirConcessaoObrigatoriaEDecisaoInvalidaAsync(resposta);
    }

    [Fact(DisplayName = "Envio da gestão com a concessão informada que não é do perfil segue recusado como decisões inválidas")]
    public async Task EnvioDaGestao_ConcessaoInformadaInexistente_SegueDecisoesInvalidas()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient gestao = await GestaoAsync();

        using HttpResponseMessage resposta = await EnviarDecisoesDaGestaoAsync(gestao, cenario.PerfilId, [Decisao(Guid.NewGuid(), "MIGRAR")]);

        await ConferirRecusaDaMigracaoAsync(resposta, HttpStatusCode.UnprocessableEntity, "decisoes_invalidas");
    }

    [Theory(DisplayName = "Etapa da proteção de dados com decisão sem concessão, omitida ou nula, é recusada como obrigatória")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EtapaDaProtecao_ConcessaoAusente_RecusaObrigatorio(bool omitida)
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient protecao = await ProtecaoAsync();

        using HttpResponseMessage resposta = await EnviarAsync(
            protecao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/protecao-de-dados"), new { decisoes = new[] { DecisaoSemConcessao(omitida) } });

        await RecusaDeCampoObrigatorioNoDominio.ConferirAsync(resposta, "decisoes[0].concessaoId");
    }

    [Fact(DisplayName = "Quem não tem a permissão da etapa é recusado antes da conferência da lista")]
    public async Task EnvioDaGestao_SemPermissao_RecusaAntesDaConferencia()
    {
        RevisaoAberta cenario = await AbrirRevisaoAsync(Leandro);
        using HttpClient semPermissao = await ClienteComPermissoesAsync(Leandro, "autorizacao:permissoes:consultar-catalogo");

        using HttpResponseMessage resposta = await EnviarAsync(
            semPermissao, HttpMethod.Post, RotaDaRevisao(cenario.PerfilId, "/decisoes"), new { decisoes = new[] { DecisaoSemConcessao(true) } });

        resposta.StatusCode.Should().Be(HttpStatusCode.Forbidden, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirConcessaoObrigatoriaEDecisaoInvalidaAsync(HttpResponseMessage resposta)
    {
        string corpo = await resposta.Content.ReadAsStringAsync();
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity, corpo);
        corpo.Should().Contain("decisoes[0].concessaoId").And.Contain(RecusaDeCampoObrigatorioNoDominio.Code).And.Contain(DecisoesInvalidas);
    }

    private static Dictionary<string, object?> DecisaoSemConcessao(bool omitida, string decisaoPedida = "MIGRAR")
    {
        Dictionary<string, object?> decisao = new() { ["decisao"] = decisaoPedida };
        if (!omitida)
        {
            decisao["concessaoId"] = null;
        }

        return decisao;
    }

    private static async Task<string[]> SituacaoDeTodasAsync(HttpClient cliente, RevisaoAberta cenario)
    {
        JsonElement revisao = await RevisaoAsync(cliente, cenario.PerfilId);

        return [.. cenario.Concessoes.Values.Select(id => SituacaoDe(revisao, id))];
    }
}
