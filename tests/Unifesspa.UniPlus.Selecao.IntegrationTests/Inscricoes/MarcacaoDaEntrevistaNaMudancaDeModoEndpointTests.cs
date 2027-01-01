namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

using Wolverine.Runtime;
using Wolverine.Transports;

using static DocumentosDaConvocacaoPelaBordaDeTeste;
using static EntrevistaNaConvocacaoDeTeste;

[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MarcacaoDaEntrevistaNaMudancaDeModoEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    public async Task InitializeAsync() => await ConsumidorDoEncaminhamento(fixture).StopAndDrainAsync();

    public async Task DisposeAsync() => await ConsumidorDoEncaminhamento(fixture).StartAsync();

    [Fact]
    public async Task Conferir_ModoAlteradoParaManual_PreservaSessaoEDeixaOutraPessoaSemSessao()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        using HttpClient outra = await candidata.InscreverOutraPessoaAsync(candidata.Host);
        Guid outraInscricao = (await InscricaoPelaBordaDeTeste.LerAsync(outra, processo.Id)).GetProperty("id").GetGuid();
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        IReadOnlyList<Guid> convocacoes = await candidata.ConvocarAsync("AC", candidata.InscricaoId, outraInscricao);
        await ConferirMudancaParaManualAsync(candidata, outra, bancas, convocacoes);
    }

    private async Task ConferirMudancaParaManualAsync(CandidataInscritaDeTeste candidata, HttpClient outra,
        ConvocadosParaAsBancasDeTeste bancas, IReadOnlyList<Guid> convocacoes)
    {
        IListeningAgent agente = candidata.Host.Services.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://selecao_aviso_da_sessao/")) ?? throw new InvalidOperationException();
        IListeningAgent agenteDaFixture = fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://selecao_aviso_da_sessao/")) ?? throw new InvalidOperationException();
        await agente.StopAndDrainAsync();
        try
        {
            await agenteDaFixture.StopAndDrainAsync();
            await EnviarAceitoAsync(candidata, convocacoes[0], await ETagAsync(candidata, convocacoes[0]));
            (await bancas.AguardarEncaminhamentosAsync(convocacoes[0])).Should().ContainSingle();
            await ConferirSessaoAposMudancaAsync(candidata, outra, bancas, convocacoes);
        }
        finally
        {
            if (agenteDaFixture.Status != ListeningStatus.Accepting) await agenteDaFixture.StartAsync();
            if (agente.Status != ListeningStatus.Accepting) await agente.StartAsync();
        }
    }

    private static async Task ConferirSessaoAposMudancaAsync(CandidataInscritaDeTeste candidata, HttpClient outra,
        ConvocadosParaAsBancasDeTeste bancas, IReadOnlyList<Guid> convocacoes)
    {
        Guid banca = bancas.Bancas[0];
        SessaoAgendada antes = await candidata.ConsultarAsync(db => db.SessoesDaBanca.SingleAsync(s => s.BancaId == banca));
        Guid participacao = await candidata.ConsultarAsync(db => db.ParticipantesDaSessao.Where(p => p.SessaoId == antes.Id).Select(p => p.Id).SingleAsync());
        await EsperaPorCondicao.AguardarAsync(async _ => await ContarAvisosAsync(candidata, participacao) > 0,
            TimeSpan.FromSeconds(30), () => Task.FromResult("O aviso da sessão não chegou à fila."));
        (await ContarAvisosAsync(candidata, participacao)).Should().Be(1);
        await MudarParaManualAsync(candidata, banca);
        await ConferirPendenciasAsync(candidata);
        await EnviarOutraConvocacaoAsync(candidata, outra, convocacoes[1]);
        await ConferirPendenciasAsync(candidata);
        await ConferirParticipacoesAsync(candidata, bancas, convocacoes[1], antes, participacao);
    }

    private static async Task EnviarOutraConvocacaoAsync(CandidataInscritaDeTeste candidata, HttpClient outra, Guid convocacao)
    {
        using HttpResponseMessage aberta = await candidata.AbrirAsync(convocacao, Habilitacao, outra);
        string etag = (await aberta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eTag").GetString()!;
        using HttpResponseMessage enviada = await candidata.EnviarFormularioAsync(convocacao, Habilitacao, new { }, etag, cliente: outra);
        enviada.StatusCode.Should().Be(HttpStatusCode.OK);
        await EncaminharDeNovoAsync(candidata, convocacao);
    }

    private static async Task ConferirParticipacoesAsync(CandidataInscritaDeTeste candidata, ConvocadosParaAsBancasDeTeste bancas,
        Guid outraConvocacao, SessaoAgendada antes, Guid participacao)
    {
        SessaoAgendada depois = await candidata.ConsultarAsync(db => db.SessoesDaBanca.SingleAsync(s => s.BancaId == antes.BancaId));
        Agendamento(depois).Should().Be(Agendamento(antes));
        (await ContarAvisosAsync(candidata, participacao)).Should().Be(1);
        (await bancas.EncaminhamentosAsync(outraConvocacao)).Should().BeEmpty();
        (await candidata.ConsultarAsync(db => db.ParticipantesDaSessao.CountAsync(p => p.SessaoId == antes.Id))).Should().Be(1);
        (await candidata.ConsultarAsync(db =>
            (from p in db.ParticipantesDaSessao
             join a in db.AvaliacoesDaConvocacao on p.AvaliacaoId equals a.Id
             join e in db.EncaminhamentosDaConvocacao on a.EncaminhamentoId equals e.Id
             where e.ConvocacaoId == outraConvocacao
             select p.Id).CountAsync())).Should().Be(0);
    }

    // Fora as salas por vídeo, preparadas em segundo plano: elas mudam sem relação com o modo.
    private static object Agendamento(SessaoAgendada sessao) => new
    {
        sessao.Id,
        sessao.BancaId,
        sessao.ChamadaId,
        sessao.Forma,
        sessao.IniciaEm,
        sessao.TerminaEm,
        sessao.Local,
        sessao.VersaoDaSessao,
        sessao.NumeroDoAviso,
        sessao.NumeroDaUltimaAlteracao,
        sessao.NumeroDaRemarcacao,
    };

    private static Task<int> MudarParaManualAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DefinicaoDaFormaDeEncaminhamento anterior = await db.FormasDeEncaminhamento.SingleAsync(f => f.BancaId == banca);
        db.FormasDeEncaminhamento.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(candidata.Processo.Id, banca,
            anterior.ComoFormaEmVigor(), FormaDeEncaminhamento.Manual, new PessoaDaBanca("emissor", "unidade"),
            new DateTimeOffset(2026, 2, 5, 12, 0, 0, TimeSpan.Zero)));
        return await db.SaveChangesAsync();
    });
}
