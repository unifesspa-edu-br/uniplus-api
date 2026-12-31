namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AgendaPelaRotaDeTeste;

[Collection(CascadingCollection.Name)]
public sealed class DadosSensiveisNaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listas_PresidenciaSemPermissaoSensivel_TrazemDados(bool sessao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        await PrepararPessoaAsync(agenda, sessao);
        ConferirDados(await PessoaAsync(agenda, sessao), true, true);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Listas_Unidade_ProjetaConformePermissao(bool sessao, bool sensivel)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        if (sensivel) await agenda.ConcederAsync(PermissaoSelecao.DadosSensiveisConsultar);
        await PrepararPessoaAsync(agenda, sessao);
        ConferirDados(await PessoaAsync(agenda, sessao), sensivel, true);
    }

    [Fact]
    public async Task Sessoes_IntegranteSemPermissaoSensivel_OmiteDados()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await PrepararPessoaAsync(agenda, true);
        agenda.EntrarOutraPessoa();
        await agenda.HabilitarParaConsultarAsync();
        ConferirDados(await PessoaAsync(agenda, true), false, false);
    }

    [Fact]
    public async Task SemSessao_IntegranteQueSoConsulta_Recusa()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.HabilitarParaConsultarAsync();
        using HttpResponseMessage resposta = await agenda.ObterAsync(SemSessao);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(Sessoes)]
    [InlineData(SemSessao)]
    public async Task Listas_PresidenciaComDesignacaoEncerrada_Recusa(string rota)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaConduzir);
        DesignacaoNaBanca designacao = await agenda.DesignarAsync(FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca gravada = await agenda.Cenario.Contexto.Set<DesignacaoNaBanca>().SingleAsync(item => item.Id == designacao.Id);
        gravada.Revogar(new PessoaDaBanca(TestAuthHandler.DefaultIssuer, agenda.Conta), DateTimeOffset.UtcNow).IsSuccess.Should().BeTrue();
        await agenda.Cenario.Contexto.SaveChangesAsync();
        using HttpResponseMessage resposta = await agenda.ObterAsync(rota);
        resposta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task PrepararPessoaAsync(AgendaPelaRotaDeTeste agenda, bool sessao)
    {
        (ConvocacaoDaChamada convocacao, Guid chamadaId) = await agenda.NovaConvocacaoComChamadaAsync(2);
        AtualizacaoDasSalasDaSessaoTests.RegistrarGmail(agenda, convocacao);
        await agenda.Cenario.Contexto.SaveChangesAsync();
        if (sessao) await agenda.AgendarAsync(convocacao.Id, chamadaId: chamadaId);
    }

    private static async Task<JsonElement> PessoaAsync(AgendaPelaRotaDeTeste agenda, bool sessao)
    {
        JsonElement lista = await agenda.CorpoAsync(sessao ? Sessoes : SemSessao, sessao ? "sessao-da-banca" : "convocacao-sem-sessao-da-banca");
        return sessao ? lista[0].GetProperty("participantes")[0] : lista[0];
    }

    private static void ConferirDados(JsonElement pessoa, bool permitido, bool podeAgendar)
    {
        pessoa.TryGetProperty("curso", out _).Should().Be(podeAgendar);
        pessoa.TryGetProperty("cidadeDoLocalDeOferta", out _).Should().Be(podeAgendar);
        ConferirGmail(pessoa, podeAgendar);
        pessoa.TryGetProperty("modalidade", out JsonElement modalidade).Should().Be(permitido);
        pessoa.TryGetProperty("deficiencias", out JsonElement deficiencias).Should().Be(permitido);
        if (!permitido) return;
        modalidade.GetProperty("codigo").GetString().Should().NotBeNullOrWhiteSpace();
        modalidade.GetProperty("nome").GetString().Should().NotBeNullOrWhiteSpace();
        deficiencias.GetArrayLength().Should().Be(0);
    }

    private static void ConferirGmail(JsonElement pessoa, bool podeAgendar)
    {
        pessoa.TryGetProperty("gmail", out JsonElement gmail).Should().Be(podeAgendar);
        pessoa.TryGetProperty("gmailConfirmado", out JsonElement confirmado).Should().Be(podeAgendar);
        if (podeAgendar)
        {
            gmail.GetString().Should().Be("candidata@gmail.com");
            confirmado.GetBoolean().Should().BeTrue();
        }
    }
}
