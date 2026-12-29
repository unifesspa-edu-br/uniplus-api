namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Net;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ParecerDosDocumentos;

using static AgendaPelaRotaDeTeste;

/// <summary>A falta continua impedindo a avaliação e a remarcação após informar os links.</summary>
[Collection(CascadingCollection.Name)]
public sealed class FaltaDepoisDosLinksEndpointTests(CascadingFixture fixture, ApisDaAgenda apis) : IClassFixture<ApisDaAgenda>
{
    [Theory(DisplayName = "A falta continua vigente após informar ou trocar os links")]
    [InlineData(false, "https://salas.example.org/entrevista", null)]
    [InlineData(true, "https://salas.example.org/outra-entrevista", null)]
    [InlineData(true, null, "https://salas.example.org/outra-discussao")]
    public async Task InformarLinks_ComFalta_VigenciaERecusaDaRemarcacaoContinuam(
        bool comLinksAnteriores, string? entrevista, string? discussao)
    {
        await using AgendaPelaRotaDeTeste agenda = await CriarAsync(apis, fixture, porVideoconferencia: true);
        await using MotivosDaFaltaDeTeste motivos = new(agenda.Cenario, agenda.Banca);
        Guid motivo = await motivos.IncluirAsync();
        (Guid sessao, Guid participacao, Guid avaliacao, string unidade) = await PrepararAsync(agenda);
        if (comLinksAnteriores) await InformarAsync(agenda, sessao, 1, LinkDaEntrevista, LinkDaDiscussao);
        int versao = comLinksAnteriores ? 2 : 1;
        await RegistrarFaltaAsync(agenda, sessao, participacao, motivo, versao);
        await InformarAsync(agenda, sessao, ++versao, entrevista, discussao);

        using IServiceScope escopo = agenda.Servicos.CreateScope();
        IAgendaDasBancasRepository repositorio = escopo.ServiceProvider.GetRequiredService<IAgendaDasBancasRepository>();
        (await repositorio.TemFaltaVigenteAsync(avaliacao, CancellationToken.None)).Should().BeTrue();
        agenda.VoltarA(unidade);
        await ConferirRecusaDaRemarcacaoAsync(agenda, sessao, ++versao);
    }

    private static async Task<(Guid Sessao, Guid Participacao, Guid Avaliacao, string Unidade)> PrepararAsync(AgendaPelaRotaDeTeste agenda)
    {
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        string unidade = agenda.Conta;
        Guid sessao = await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);
        var participante = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(item => item.SessaoId == sessao).Select(item => new { item.Id, item.AvaliacaoId }).SingleAsync();
        agenda.EntrarOutraPessoa();
        await agenda.ConcederPerfilAsync("Análise dos convocados");
        await agenda.HabilitarParaConduzirAsync(FuncaoNaBanca.Presidencia);
        return (sessao, participante.Id, participante.AvaliacaoId, unidade);
    }

    private static async Task RegistrarFaltaAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, Guid participacao, Guid motivo, int versao)
    {
        await AgendaDasBancasNoBancoDeTeste.ComecarAsync(agenda.Cenario.Contexto, sessao, terminada: true);
        using HttpResponseMessage falta = await agenda.GravarAsync($"{Sessoes}/{sessao}/presencas",
            new { registros = new[] { new { participacaoId = participacao, situacao = "FALTA", motivoId = motivo } } }, $"\"{versao}\"");
        falta.StatusCode.Should().Be(HttpStatusCode.Created, await falta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirRecusaDaRemarcacaoAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, int versao)
    {
        using HttpResponseMessage alteracao = await agenda.GravarAsync($"{Sessoes}/{sessao}/alteracoes",
            new { inicio = Inicio, termino = Inicio.AddHours(1), local = (string?)null, motivoDaRemarcacao = "Motivo fictício." },
            $"\"{versao}\"");
        await DisputaPelaRotaDeTeste.ConferirRecusaAsync(alteracao, HttpStatusCode.Conflict,
            "uniplus.selecao.sessao_da_banca.remarcacao_impedida");
    }

    private static async Task InformarAsync(AgendaPelaRotaDeTeste agenda, Guid sessao, int versao, string? entrevista, string? discussao)
    {
        using HttpResponseMessage resposta = await agenda.GravarAsync($"{Sessoes}/{sessao}/links",
            new { linkDaEntrevista = entrevista, linkDaDiscussao = discussao }, $"\"{versao}\"");
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }
}
