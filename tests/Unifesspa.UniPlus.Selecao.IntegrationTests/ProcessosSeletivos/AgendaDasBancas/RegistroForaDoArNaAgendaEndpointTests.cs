namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;

using static AgendaPelaRotaDeTeste;

/// <summary>Nas consultas e nas gravações da agenda, o que acontece quando o registro de acesso está fora do ar.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RegistroForaDoArNaAgendaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Theory(DisplayName = "Com o registro de acesso fora do ar, a resposta é 503 e não traz dado algum")]
    [MemberData(nameof(AcessoAAgendaEndpointTests.Leituras), MemberType = typeof(AcessoAAgendaEndpointTests))]
    public async Task Ler_RegistroForaDoAr_Responde503SemDado(string rota)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, registroForaDoAr: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar);
        await agenda.HabilitarParaConsultarAsync();
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;

        using HttpResponseMessage resposta = await agenda.ObterAsync(AcessoAAgendaEndpointTests.Caminho(rota));

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain("UNI-").And.NotContain(convocacao.ToString());
    }

    [Theory(DisplayName = "Com o registro de acesso fora do ar, a gravação responde 503 e nada é gravado")]
    [MemberData(nameof(RecusasDaAgendaPelaRotaTests.Gravacoes), MemberType = typeof(RecusasDaAgendaPelaRotaTests))]
    public async Task Gravar_RegistroForaDoAr_Responde503SemGravar(string caminho)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, registroForaDoAr: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;

        using HttpResponseMessage resposta = await agenda.GravarAsync(caminho, agenda.PedidoDeSessao(convocacao), "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await resposta.Content.ReadAsStringAsync()).Should().NotContain(convocacao.ToString());
        (await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking()
            .CountAsync(sessao => sessao.ProcessoSeletivoId == agenda.Cenario.ProcessoId)).Should().Be(0);
    }

    [Fact]
    public async Task Informar_RegistroDaSessaoForaDoAr_Responde503SemGravar()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(
            apis, fixture, porVideoconferencia: true, tipoSemRegistro: ResourceTiposSelecao.SessaoDaBanca);
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        await agenda.GravarLinksAsync(sessao);
        object corpo = new { linkDaEntrevista = "https://salas.example.org/outra" };

        using HttpResponseMessage resposta = await agenda.GravarAsync(InformarLinksDaSessaoEndpointTests.Rota(sessao), corpo, "\"1\"");

        resposta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await agenda.Cenario.Contexto.AlteracoesDaSessao.AnyAsync(alteracao => alteracao.SessaoId == sessao)).Should().BeFalse();
    }
}
