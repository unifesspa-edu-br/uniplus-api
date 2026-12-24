namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Cryptography;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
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
        await EntrarComoAPessoaAsync(agenda, (await agenda.NovaConvocacaoAsync()).InscricaoId);

        using HttpResponseMessage resposta = await ObterAsync(agenda);

        (await AgendaPelaRotaDeTeste.CorpoAsync(resposta, HttpStatusCode.OK, "sessao-da-inscricao")).GetArrayLength().Should().Be(0);
    }

    [Fact(DisplayName = "Quem tem o CPF da inscrição em outra conta recebe 403, e quem não se inscreveu recebe 404")]
    public async Task Listar_OutraContaOuSemInscricao_Recusa()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);

        using HttpResponseMessage semInscricao = await ObterAsync(agenda);
        await EntrarComoAPessoaAsync(agenda, (await agenda.NovaConvocacaoAsync()).InscricaoId);
        agenda.EntrarOutraPessoa();
        using HttpResponseMessage outraConta = await ObterAsync(agenda);

        semInscricao.StatusCode.Should().Be(HttpStatusCode.NotFound);
        outraConta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact(DisplayName = "A versão de formato que não existe é recusada com 406")]
    public async Task Listar_VersaoDeFormatoInexistente_Responde406()
    {
        await using AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarAsync(apis, fixture);
        await EntrarComoAPessoaAsync(agenda, (await agenda.NovaConvocacaoAsync()).InscricaoId);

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

    private static string Rota(AgendaPelaRotaDeTeste agenda) => $"/api/selecao/processos-seletivos/{agenda.Cenario.ProcessoId}/inscricao/sessoes-da-banca";

    private static Task<HttpResponseMessage> ObterAsync(AgendaPelaRotaDeTeste agenda) => agenda.EnviarAsync(HttpMethod.Get, Rota(agenda));

    private static async Task<Guid> AgendarEEntrarComoAPessoaAsync(AgendaPelaRotaDeTeste agenda, bool porVideoconferencia)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        ConvocacaoDaChamada convocacao = await agenda.NovaConvocacaoAsync();
        Guid sessao = await agenda.AgendarAsync(convocacao.Id, porVideoconferencia);
        if (porVideoconferencia) await agenda.GravarLinksAsync(sessao);
        await EntrarComoAPessoaAsync(agenda, convocacao.InscricaoId);
        return sessao;
    }

    // Quem agendou sai, e a inscrição passa a ser da pessoa que entra, com o CPF que o token de teste traz.
    private static async Task EntrarComoAPessoaAsync(AgendaPelaRotaDeTeste agenda, Guid inscricaoId)
    {
        agenda.EntrarOutraPessoa();
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        CalculadorDoIndiceCegoDoCpf indice = escopo.ServiceProvider.GetRequiredService<CalculadorDoIndiceCegoDoCpf>();
        InscricaoRecord inscricao = await agenda.Cenario.Contexto.Inscricoes.SingleAsync(gravada => gravada.Id == inscricaoId);
        inscricao.CpfIndice = await indice.ComputarAsync(TestAuthHandler.CpfPadrao, CancellationToken.None);
        (inscricao.EmissorToken, inscricao.ContaId) = (TestAuthHandler.DefaultIssuer, agenda.Conta);
        await agenda.Cenario.Contexto.SaveChangesAsync();
    }
}
