namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;


using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

/// <summary>O que a própria pessoa convocada vê das sessões dela, e o que nunca aparece para ela.</summary>
[Collection(CascadingCollection.Name)]
public sealed class SessoesDaInscricaoEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact(DisplayName = "A pessoa recebe o horário e o link da entrevista, e nada indica que a banca tem outra sala")]
    public async Task Listar_Videoconferencia_NaoRevelaADiscussao()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, porVideoconferencia: true);
        Guid sessao = await AgendarEEntrarComoAPessoaAsync(agenda, porVideoconferencia: true);

        using HttpResponseMessage resposta = await ObterAsync(agenda);

        JsonElement corpo = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.OK, "sessao-da-inscricao");
        LeituraPelaRotaDeTeste.Campos(corpo.EnumerateArray().Single()).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma", "link");
        corpo[0].GetProperty("nomeDaEtapa").GetString().Should().NotBeNullOrWhiteSpace();
        corpo[0].GetProperty("link").GetString().Should().Be(AgendaPelaRotaDeTeste.LinkDaEntrevista);
        corpo.GetRawText().Should().NotContainEquivalentOf("discussao").And.NotContain(sessao.ToString()).And.NotContain(agenda.Banca.BancaId.ToString());
        resposta.Headers.ETag.Should().BeNull();
    }

    [Fact]
    public async Task Listar_Presencial_TrazOLocal()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);
        await AgendarEEntrarComoAPessoaAsync(agenda, porVideoconferencia: false);

        using HttpResponseMessage resposta = await ObterAsync(agenda);

        JsonElement corpo = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.OK, "sessao-da-inscricao");
        LeituraPelaRotaDeTeste.Campos(corpo.EnumerateArray().Single()).Should().Equal("nomeDaEtapa", "inicio", "termino", "forma", "local");
    }

    [Fact]
    public async Task Listar_ConvocadaSemSessao_DevolveListaVazia()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);
        await agenda.EntrarComoAPessoaAsync((await agenda.NovaConvocacaoAsync()).InscricaoId);

        using HttpResponseMessage resposta = await ObterAsync(agenda);

        (await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.OK, "sessao-da-inscricao")).GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Quem tem o CPF da inscrição em outra conta recebe 403, e quem não se inscreveu recebe 404")]
    public async Task Listar_OutraContaOuSemInscricao_Recusa()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);

        using HttpResponseMessage semInscricao = await ObterAsync(agenda);
        await agenda.EntrarComoAPessoaAsync((await agenda.NovaConvocacaoAsync()).InscricaoId);
        agenda.EntrarOutraPessoa();
        using HttpResponseMessage outraConta = await ObterAsync(agenda);

        semInscricao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        outraConta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "A versão de formato que não existe é recusada com 406")]
    public async Task Listar_VersaoDeFormatoInexistente_Responde406()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);
        await agenda.EntrarComoAPessoaAsync((await agenda.NovaConvocacaoAsync()).InscricaoId);

        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Get, Rota(agenda),
            completar: static pedido => pedido.Headers.Accept.ParseAdd("application/vnd.uniplus.sessao-da-inscricao.v9+json"));

        resposta.StatusCode.Should().Be(HttpStatusCode.NotAcceptable);
    }

    [Fact]
    public async Task Listar_SemIdentidade_Responde401()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);

        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Get, Rota(agenda), autenticada: false);

        resposta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory(DisplayName = "A tolerância é a que valia quando a sessão foi marcada; sem ela naquele momento, o campo não sai")]
    [InlineData(10)]
    [InlineData(null)]
    public async Task Listar_CadastroMudadoDepois_MantemOQueValiaNaMarcacao(int? naMarcacao)
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar, PermissaoSelecao.BancasDesignar);
        if (naMarcacao is { } antes) await DefinirToleranciaAsync(agenda, antes, revisao: 0);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        await agenda.GravarLinksAsync(await agenda.AgendarAsync(convocacao.Id, porVideoconferencia: true));
        await DefinirToleranciaAsync(agenda, 20, revisao: naMarcacao is null ? 0 : 1);
        await agenda.EntrarComoAPessoaAsync(convocacao.InscricaoId);

        using HttpResponseMessage resposta = await ObterAsync(agenda);

        JsonElement corpo = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.OK, "sessao-da-inscricao");
        int? lida = corpo[0].TryGetProperty("toleranciaDeAtrasoDaPessoaCandidataEmMinutos", out JsonElement valor) ? valor.GetInt32() : null;
        lida.Should().Be(naMarcacao);
        corpo.GetRawText().Should().NotContain(AgendaPelaRotaDeTeste.LinkDaDiscussao);
    }

    private static string Rota(AgendaPelaRotaDeTeste agenda) => $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}/inscricao/sessoes-da-banca";

    private static Task<HttpResponseMessage> ObterAsync(AgendaPelaRotaDeTeste agenda) => agenda.EnviarAsync(HttpMethod.Get, Rota(agenda));

    private static async Task DefinirToleranciaAsync(AgendaPelaRotaDeTeste agenda, int minutos, int revisao)
    {
        string rota = $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}/fases/{agenda.Banca.FaseId}"
            + $"/etapas/{agenda.Banca.EtapaId}/bancas/{agenda.Banca.BancaId}/parametros-da-entrevista";
        using HttpResponseMessage resposta = await agenda.EnviarAsync(HttpMethod.Put, rota,
            new { duracaoEmMinutos = 60, toleranciaDeAtrasoDaPessoaCandidataEmMinutos = minutos },
            pedido => pedido.Headers.TryAddWithoutValidation("If-Match", $"\"{revisao}\""));
        resposta.StatusCode.Should().Be(HttpStatusCode.NoContent, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task<Guid> AgendarEEntrarComoAPessoaAsync(AgendaPelaRotaDeTeste agenda, bool porVideoconferencia)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia);
        if (porVideoconferencia) await agenda.GravarLinksAsync(sessao);
        await agenda.EntrarComoAPessoaAsync(convocacao.InscricaoId);
        return sessao;
    }
}
