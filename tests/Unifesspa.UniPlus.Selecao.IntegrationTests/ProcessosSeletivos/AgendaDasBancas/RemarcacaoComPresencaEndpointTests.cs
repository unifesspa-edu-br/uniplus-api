namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Authentication;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static AgendaPelaRotaDeTeste;

/// <summary>Os três pedidos que remarcam uma pessoa com presença registrada, pela API.</summary>
[Collection(CascadingCollection.Name)]
public sealed class RemarcacaoComPresencaEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    private const string Motivo = "Motivo fictício da remarcação.";
    private const string Local = "Sala 4 do prédio de teste";

    [Fact]
    public async Task Alterar_SoOLocalComPresenca_PreservaORegistroEExigeMotivoParaHorario()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        Marcada marcada = await ComPresencaAsync(agenda);
        SessaoAgendada sessao = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(item => item.Id == marcada.Sessao);
        using HttpResponseMessage alterada = await agenda.GravarAsync($"{Sessoes}/{marcada.Sessao}/alteracoes",
            new { inicio = sessao.IniciaEm, termino = sessao.TerminaEm, local = Local }, "\"2\"");
        alterada.StatusCode.Should().Be(HttpStatusCode.Created, await alterada.Content.ReadAsStringAsync());
        JsonElement lida = (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).EnumerateArray().Single();
        lida.GetProperty("acoes").GetProperty("alterarHorario").GetProperty("exigeMotivoDaRemarcacao").GetBoolean().Should().BeTrue();
        (await agenda.Cenario.Contexto.PresencasNaSessao.AsNoTracking().CountAsync(item => item.ParticipacaoId == marcada.Participacao)).Should().Be(1);
    }

    [Fact]
    public async Task Alterar_SoLocalInvalidoComMotivo_DevolveAsDuasRecusas()
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        Marcada marcada = await ComPresencaAsync(agenda);
        SessaoAgendada sessao = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(item => item.Id == marcada.Sessao);
        using HttpResponseMessage resposta = await agenda.GravarAsync($"{Sessoes}/{marcada.Sessao}/alteracoes",
            new { inicio = sessao.IniciaEm, termino = sessao.TerminaEm, local = "Sala\0 2", motivoDaRemarcacao = Motivo }, "\"2\"");
        resposta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        JsonElement problema = await AssuncaoPelaRotaDeTeste.CorpoAsync(resposta);
        problema.GetProperty("errors").EnumerateArray().Select(static erro => (erro.GetProperty("field").GetString(), erro.GetProperty("code").GetString()))
            .Should().Equal(("local", "uniplus.selecao.sessao_da_banca.acesso_invalido"),
                ("motivoDaRemarcacao", "uniplus.selecao.sessao_da_banca.motivo_da_remarcacao_invalido"));
    }

    [Theory(DisplayName = "O pedido sem motivo é recusado; com ele, grava o motivo cifrado, conserva a presença e não o devolve")]
    [InlineData("alteracoes")]
    [InlineData("participantes")]
    [InlineData("sessoes")]
    public async Task Remarcar_QuemTemPresenca_PedeOMotivo(string pedido)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture);
        Marcada marcada = await ComPresencaAsync(agenda);
        Guid destino = pedido == "participantes"
            ? await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, inicio: Inicio.AddDays(1))
            : marcada.Sessao;

        await ConferirSemMotivoAsync(agenda, pedido, destino, marcada);
        DateTimeOffset antes = DateTimeOffset.UtcNow.AddSeconds(-1);
        using HttpResponseMessage gravada = await RemarcarAsync(agenda, pedido, destino, marcada, Motivo);

        gravada.StatusCode.Should().Be(HttpStatusCode.Created, await gravada.Content.ReadAsStringAsync());
        (await gravada.Content.ReadAsStringAsync()).Should().NotContain(Motivo);
        await ConferirGravadoAsync(agenda, pedido, marcada, antes, DateTimeOffset.UtcNow.AddSeconds(1));
        (await agenda.CorpoAsync(Sessoes, "sessao-da-banca")).GetRawText().Should().NotContain(Motivo);
    }

    private sealed record Marcada(Guid Sessao, Guid Convocacao, Guid Participacao);

    // A unidade marca, a sessão termina, a presidência registra a presença e a unidade volta a fazer os pedidos.
    private static async Task<Marcada> ComPresencaAsync(AgendaPelaRotaDeTeste agenda)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;
        Guid sessao = await agenda.AgendarAsync(convocacao);
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(participante => participante.SessaoId == sessao).Select(participante => participante.Id).SingleAsync();
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao, terminada: true);
        await RegistrarPresencaAsync(agenda, sessao, participacao);
        return new(sessao, convocacao, participacao);
    }

    private static async Task RegistrarPresencaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao)
    {
        string daUnidade = agenda.Conta;
        agenda.EntrarOutraPessoa();
        await agenda.ConcederPerfilAsync("Análise dos convocados");
        await agenda.DesignarAsync(FuncaoNaBanca.Presidencia);
        using HttpResponseMessage registrada = await agenda.GravarAsync($"{Sessoes}/{sessao}/presencas",
            new { registros = new[] { new { participacaoId = participacao, situacao = "PRESENTE" } } }, "\"1\"");
        registrada.StatusCode.Should().Be(HttpStatusCode.Created, await registrada.Content.ReadAsStringAsync());
        agenda.VoltarA(daUnidade);
    }

    private static Task<HttpResponseMessage> RemarcarAsync(
        AgendaPelaRotaDeTeste agenda, string pedido, Guid destino, Marcada marcada, string? motivo)
    {
        object[] participantes = [new { convocacaoId = marcada.Convocacao, participacaoAnteriorId = marcada.Participacao }];
        DateTimeOffset inicio = Inicio.AddDays(2);
        return pedido switch
        {
            "alteracoes" => agenda.GravarAsync($"{Sessoes}/{destino}/alteracoes",
                new { inicio, termino = inicio.AddHours(1), local = Local, motivoDaRemarcacao = motivo }, "\"2\""),
            "participantes" => agenda.GravarAsync($"{Sessoes}/{destino}/participantes",
                new { participantes, motivoDaRemarcacao = motivo }, "\"1\""),
            _ => MarcarNovaSessaoAsync(agenda, inicio, participantes, motivo),
        };
    }

    private static Task<HttpResponseMessage> MarcarNovaSessaoAsync(
        AgendaPelaRotaDeTeste agenda, DateTimeOffset inicio, object[] participantes, string? motivo) =>
        agenda.GravarAsync(Sessoes, new
        {
            chamadaId = agenda.ChamadaId,
            inicio,
            termino = inicio.AddHours(1),
            local = Local,
            participantes,
            motivoDaRemarcacao = motivo,
        });

    private static async Task ConferirSemMotivoAsync(AgendaPelaRotaDeTeste agenda, string pedido, Guid destino, Marcada marcada)
    {
        using HttpResponseMessage recusada = await RemarcarAsync(agenda, pedido, destino, marcada, motivo: null);

        const string codigo = "uniplus.selecao.sessao_da_banca.motivo_da_remarcacao_invalido";
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(recusada, HttpStatusCode.UnprocessableEntity, codigo);
        (await recusada.Content.ReadAsStringAsync()).Should().Contain("motivoDaRemarcacao");
    }

    private static async Task ConferirGravadoAsync(
        AgendaPelaRotaDeTeste agenda, string pedido, Marcada marcada, DateTimeOffset antes, DateTimeOffset depois)
    {
        UniPlusDbContext contexto = agenda.Cenario.Contexto;
        (TextoSensivelCifrado? motivo, string? emissor, string? conta, DateTimeOffset instante) = pedido == "alteracoes"
            ? await LerAlteracaoAsync(contexto, marcada.Sessao)
            : await LerParticipacaoAsync(contexto, marcada.Participacao);
        (emissor, conta).Should().Be((TestAuthHandler.DefaultIssuer, agenda.Conta));
        instante.Should().BeOnOrAfter(antes).And.BeOnOrBefore(depois);
        Encoding.UTF8.GetString(motivo!.ParaBytes()).Should().NotContain(Motivo);
        using IServiceScope escopo = agenda.Servicos.CreateScope();
        ICifradorDeTextoSensivel cifrador = escopo.ServiceProvider.GetRequiredService<ICifradorDeTextoSensivel>();
        (await cifrador.DecifrarAsync(motivo, CancellationToken.None)).ParaTexto().Should().Be(Motivo);
        (await contexto.PresencasNaSessao.AsNoTracking().CountAsync(item => item.ParticipacaoId == marcada.Participacao)).Should().Be(1);
    }

    private static async Task<(TextoSensivelCifrado?, string?, string?, DateTimeOffset)> LerAlteracaoAsync(UniPlusDbContext contexto, Guid sessao)
    {
        AlteracaoDaSessao item = await contexto.AlteracoesDaSessao.AsNoTracking().SingleAsync(item => item.SessaoId == sessao);
        return (item.MotivoDaRemarcacao, item.AlteradaPorEmissor, item.AlteradaPorContaId, item.AlteradaEm);
    }

    private static async Task<(TextoSensivelCifrado?, string?, string?, DateTimeOffset)> LerParticipacaoAsync(UniPlusDbContext contexto, Guid anterior)
    {
        ParticipanteDaSessao item = await contexto.ParticipantesDaSessao.AsNoTracking().SingleAsync(item => item.ParticipacaoAnteriorId == anterior);
        return (item.MotivoDaRemarcacao, item.IncluidaPorEmissor, item.IncluidaPorContaId, item.IncluidaEm);
    }
}
