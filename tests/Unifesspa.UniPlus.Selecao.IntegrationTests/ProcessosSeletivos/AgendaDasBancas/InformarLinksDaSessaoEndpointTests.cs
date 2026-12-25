namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using static AgendaPelaRotaDeTeste;

/// <summary>Os links das salas informados à mão pela API.</summary>
[Collection(CascadingCollection.Name)]
public sealed class InformarLinksDaSessaoEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Fact(DisplayName = "Quem conduz grava os dois links, e a pessoa convocada vê o da entrevista e nunca o da discussão")]
    public async Task Informar_DoisLinks_GravaESoAEntrevistaApareceParaAPessoa()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemConduzAsync();
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia: true);

        using HttpResponseMessage gravada = await InformarAsync(agenda, sessao, "\"1\"");

        await ConferirGravadaAsync(gravada, sessao);
        (await agenda.Cenario.Contexto.AlteracoesDaSessao.CountAsync(alteracao => alteracao.SessaoId == sessao)).Should().Be(1);
        await agenda.EntrarComoAPessoaAsync(convocacao.InscricaoId);
        using HttpResponseMessage consulta = await agenda.EnviarAsync(HttpMethod.Get,
            $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}/inscricao/sessoes-da-banca");
        JsonElement daPessoa = await AgendaPelaRotaDeTeste.CorpoAsync(consulta, HttpStatusCode.OK, "sessao-da-inscricao");
        daPessoa[0].GetProperty("link").GetString().Should().Be(LinkDaEntrevista);
        daPessoa.GetRawText().Should().NotContain(LinkDaDiscussao);
    }

    [Fact]
    public async Task Informar_MesmaChave_RepeteARespostaSemGravarDeNovo()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemConduzAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        string chave = Guid.NewGuid().ToString();

        using HttpResponseMessage original = await InformarAsync(agenda, sessao, "\"1\"", chave);
        using HttpResponseMessage repetida = await InformarAsync(agenda, sessao, "\"1\"", chave);

        await ConferirGravadaAsync(original, sessao);
        await ConferirGravadaAsync(repetida, sessao);
    }

    [Fact]
    public async Task Informar_VersaoAntiga_Responde412()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemConduzAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);

        using HttpResponseMessage resposta = await InformarAsync(agenda, sessao, "\"7\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task Informar_DoisLinksInvalidos_RecusaNosCamposSemRepetirOValor()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemConduzAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        object corpo = new { linkDaEntrevista = "http://salas.example.org/a", linkDaDiscussao = "http://salas.example.org/b" };

        using HttpResponseMessage resposta = await agenda.GravarAsync(Rota(sessao), corpo, "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        string texto = await resposta.Content.ReadAsStringAsync();
        texto.Should().NotContain("salas.example.org");
        JsonElement recusas = (await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta)).GetProperty("errors");
        recusas.EnumerateArray().Select(static recusa => recusa.GetProperty("field").GetString())
            .Should().Equal("linkDaEntrevista", "linkDaDiscussao");
    }

    [Fact(DisplayName = "Com link gravado, o acesso à sessão é registrado, e o registro fica quando o pedido é recusado depois")]
    public async Task Informar_LinksJaGravados_RegistraASessaoMesmoRecusando()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarComQuemConduzAsync();
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        await agenda.GravarLinksAsync(sessao);

        using HttpResponseMessage resposta = await InformarAsync(agenda, sessao, "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        agenda.Registros.Should().ContainSingle(registro => registro.ResourceTipo == ResourceTiposSelecao.SessaoDaBanca);
    }

    [Fact(DisplayName = "Quem só agenda pela unidade não informa os links e recebe o mesmo 404 do processo inexistente")]
    public async Task Informar_SoAgendaPelaUnidade_Responde404()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        agenda.EntrarOutraPessoa();
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);

        using HttpResponseMessage resposta = await InformarAsync(agenda, sessao, "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        resposta.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    private async Task<AgendaPelaRotaDeTeste> CriarComQuemConduzAsync()
    {
        AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        return agenda;
    }

    internal static string Rota(Guid sessao) => $"{Sessoes}/{sessao}/links";

    private static Task<HttpResponseMessage> InformarAsync(
        AgendaPelaRotaDeTeste agenda, Guid sessao, string ifMatch, string? chave = null) =>
        agenda.GravarAsync(Rota(sessao), new { linkDaEntrevista = LinkDaEntrevista, linkDaDiscussao = LinkDaDiscussao }, ifMatch, chave);

    private static async Task ConferirGravadaAsync(HttpResponseMessage resposta, Guid sessao)
    {
        JsonElement gravada = await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.Created, "sessao-da-banca-gravada");
        resposta.Headers.ETag!.Tag.Should().Be("\"2\"");
        LeituraPelaRotaDeTeste.Campos(gravada).Should().Equal("id", "versaoDaSessao");
        (gravada.GetProperty("id").GetGuid(), gravada.GetProperty("versaoDaSessao").GetInt32()).Should().Be((sessao, 2));
    }
}
