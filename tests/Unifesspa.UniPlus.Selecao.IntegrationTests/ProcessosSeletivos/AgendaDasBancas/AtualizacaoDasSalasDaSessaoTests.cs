namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using Npgsql;

using Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine;

[Collection(SalasDaSessaoNoPostgres.Nome)]
public sealed class AtualizacaoDasSalasDaSessaoTests(SalasDaSessaoFixture fixture)
{
    [Fact]
    public async Task Agendar_Videoconferencia_GravaDuasSalasProntasComLinksCifrados()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        Guid sessaoId = await AgendarAsync(agenda);
        SessaoAgendada sessao = await AguardarSituacaoAsync(agenda, sessaoId, SituacaoDaSala.Pronta);
        await ConferirLinkAsync(agenda, sessao.LinkDaEntrevista, sessao.Salas!.Entrevista.EventoId!);
        await ConferirLinkAsync(agenda, sessao.LinkDaDiscussao, sessao.Salas.Discussao.EventoId!);
        fixture.Google.Eventos.Should().BeEquivalentTo(sessao.Salas.Entrevista.EventoId, sessao.Salas.Discussao.EventoId);
    }

    [Fact]
    public async Task Atualizar_DuranteAChamadaAoGoogle_NaoMantemTransacaoAberta()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        ConcurrentQueue<IReadOnlyList<string>> observadas = new();
        fixture.Google.DuranteAChamada = async () => observadas.Enqueue(await TransacoesQueNaoTerminamAsync(agenda));
        Guid sessaoId = await AgendarAsync(agenda);
        await EsperaPorCondicao.AguardarAsync(
            _ => Task.FromResult(observadas.Count == 10 || observadas.Any(static comandos => comandos.Count > 0)),
            TimeSpan.FromSeconds(30), () => Task.FromResult("As chamadas ao Google não terminaram."));
        observadas.SelectMany(static comandos => comandos).Should().BeEmpty();
        await AguardarSituacaoAsync(agenda, sessaoId, SituacaoDaSala.Pronta);
        fixture.Conexoes.Aberturas.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Transferir_UltimaPessoa_CancelaOsDoisEventosDaOrigem()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        Guid convocacao = (await agenda.NovaConvocacaoAsync()).Id;
        Guid origem = await agenda.AgendarAsync(convocacao, porVideoconferencia: true);
        SessaoAgendada pronta = await AguardarSituacaoAsync(agenda, origem, SituacaoDaSala.Pronta);
        string entrevista = pronta.Salas!.Entrevista.EventoId!;
        string discussao = pronta.Salas.Discussao.EventoId!;
        Guid destino = await TransferirAsync(agenda, origem, convocacao);
        SessaoAgendada cancelada = await AguardarSituacaoAsync(agenda, origem, SituacaoDaSala.Cancelada);
        await AguardarSituacaoAsync(agenda, destino, SituacaoDaSala.Pronta);
        fixture.Google.Cancelados.Should().BeEquivalentTo(entrevista, discussao);
        cancelada.LinkDaEntrevista.Should().BeNull();
        cancelada.LinkDaDiscussao.Should().BeNull();
    }

    [Fact]
    public async Task Atualizar_DuasEntregasSimultaneas_CriaUmEventoPorSala()
    {
        await using AgendaPelaRotaDeTeste agenda = await PrepararAsync();
        fixture.Google.Reter();
        Guid sessaoId = await AgendarAsync(agenda);
        try
        {
            await fixture.Google.Entrada.WaitAsync(TimeSpan.FromSeconds(30));
            await EntregarAsync(agenda, sessaoId);
        }
        finally { fixture.Google.Liberar(); }
        SessaoAgendada sessao = await AguardarSituacaoAsync(agenda, sessaoId, SituacaoDaSala.Pronta);
        fixture.Google.Criacoes.Should().BeEquivalentTo(sessao.Salas!.Entrevista.EventoId, sessao.Salas.Discussao.EventoId);
    }

    private async Task<AgendaPelaRotaDeTeste> PrepararAsync()
    {
        fixture.Google.Limpar();
        AgendaPelaRotaDeTeste agenda = await AgendaPelaRotaDeTeste.CriarNoHostAsync(fixture, fixture.Factory, porVideoconferencia: true);
        await agenda.ConcederAsync(PermissaoSelecao.SessoesDaBancaAgendar, PermissaoSelecao.BancasIndicar);
        return agenda;
    }

    private static async Task<Guid> AgendarAsync(AgendaPelaRotaDeTeste agenda) =>
        await agenda.AgendarAsync((await agenda.NovaConvocacaoAsync()).Id, porVideoconferencia: true);

    private static async Task<SessaoAgendada> AguardarSituacaoAsync(AgendaPelaRotaDeTeste agenda, Guid id, SituacaoDaSala situacao)
    {
        SessaoAgendada? lida = null;
        await EsperaPorCondicao.AguardarAsync(async ct =>
        {
            lida = await agenda.Cenario.Contexto.SessoesDaBanca.AsNoTracking().SingleAsync(sessao => sessao.Id == id, ct);
            return lida.Salas?.Entrevista.Situacao == situacao && lida.Salas.Discussao.Situacao == situacao;
        }, TimeSpan.FromSeconds(30), () => Task.FromResult("As duas salas não chegaram à situação esperada."));
        return lida!;
    }

    private static async Task ConferirLinkAsync(AgendaPelaRotaDeTeste agenda, LinkDaSalaCifrado? cifrado, string eventoId)
    {
        cifrado.Should().NotBeNull();
        byte[] bytes = cifrado!.ParaBytes();
        string esperado = GoogleDasSalasDeTeste.Link(eventoId);
        Encoding.UTF8.GetString(bytes).Should().NotContain(esperado);
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        ICifradorDeLinkDaSala cifrador = escopo.ServiceProvider.GetRequiredService<ICifradorDeLinkDaSala>();
        (await cifrador.DecifrarAsync(cifrado, CancellationToken.None)).ParaTexto().Should().Be(esperado);
    }

    // O aviso por e-mail da mesma sessão corre ao mesmo tempo, e a transação dele termina logo. A do tratador, se houvesse, só terminaria
    // depois da chamada que está esperando aqui.
    private async Task<IReadOnlyList<string>> TransacoesQueNaoTerminamAsync(AgendaPelaRotaDeTeste agenda)
    {
        IReadOnlyList<string> abertas = await TransacoesAbertasAsync(agenda);
        for (int leitura = 0; abertas.Count > 0 && leitura < 50; leitura++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100));
            abertas = await TransacoesAbertasAsync(agenda);
        }

        return abertas;
    }

    private async Task<IReadOnlyList<string>> TransacoesAbertasAsync(AgendaPelaRotaDeTeste agenda)
    {
        string cadeia = agenda.Servicos.GetRequiredService<IConfiguration>().GetConnectionString("UniPlusDb")!;
        NpgsqlConnectionStringBuilder opcoes = new(cadeia) { Pooling = false };
        await using NpgsqlConnection conexao = new(opcoes.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SELECT concat_ws(' | ', state, now() - xact_start, query) FROM pg_stat_activity WHERE application_name = @nome AND xact_start IS NOT NULL", conexao);
        comando.Parameters.AddWithValue("nome", fixture.Conexoes.Nome);
        List<string> comandos = [];
        await using NpgsqlDataReader leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync()) comandos.Add(leitor.GetString(0));
        return comandos;
    }

    private static async Task<Guid> TransferirAsync(AgendaPelaRotaDeTeste agenda, Guid origem, Guid convocacao)
    {
        Guid participacao = await agenda.Cenario.Contexto.ParticipantesDaSessao.AsNoTracking()
            .Where(pessoa => pessoa.SessaoId == origem).Select(pessoa => pessoa.Id).SingleAsync();
        DateTimeOffset inicio = AgendaPelaRotaDeTeste.Inicio.AddHours(2);
        using HttpResponseMessage resposta = await agenda.GravarAsync(AgendaPelaRotaDeTeste.Sessoes, new
        {
            chamadaId = agenda.ChamadaId,
            inicio,
            termino = inicio.AddHours(1),
            local = (string?)null,
            participantes = new[] { new { convocacaoId = convocacao, participacaoAnteriorId = participacao } },
        });
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        using JsonDocument corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return corpo.RootElement.GetProperty("id").GetGuid();
    }

    private static async Task EntregarAsync(AgendaPelaRotaDeTeste agenda, Guid sessaoId)
    {
        await using AsyncServiceScope escopo = agenda.Servicos.CreateAsyncScope();
        using CancellationTokenSource prazo = new(TimeSpan.FromSeconds(30));
        AtualizarSalasDaSessao mensagem = new(agenda.Cenario.ProcessoId, agenda.Banca.BancaId, sessaoId);
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(mensagem, prazo.Token);
    }
}
