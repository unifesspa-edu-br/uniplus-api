namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using AwesomeAssertions;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Host;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Commands.Convocacoes;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Outbox.Cascading;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Wolverine;
using Wolverine.Runtime;
using Wolverine.Transports;

using static DocumentosDaConvocacaoPelaBordaDeTeste;

using ICommandBus = Unifesspa.UniPlus.Application.Abstractions.Messaging.ICommandBus;

/// <summary>O envio do formulário da convocação pede o encaminhamento às bancas na mesma transação. Pessoas fictícias.</summary>
[Collection(CascadingCollection.Name)]
[Trait("Category", "Integration")]
public sealed class MarcacaoDaEntrevistaNoEnvioEndpointTests(CascadingFixture fixture) : IAsyncLifetime
{
    private static readonly Uri FilaDoEncaminhamento = new("postgresql://selecao_encaminhamento_as_bancas/");

    // O host da fixture usa o relógio real, em que os horários do teste já passaram: com o consumidor dele parado, quem consome é o da candidata.
    public async Task InitializeAsync() => await ConsumidorDaFixture().StopAndDrainAsync();

    public async Task DisposeAsync() => await ConsumidorDaFixture().StartAsync();

    private IListeningAgent ConsumidorDaFixture() =>
        fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints.FindListeningAgent(FilaDoEncaminhamento)
            ?? throw new InvalidOperationException("O consumidor do encaminhamento às bancas não foi encontrado.");

    private static async Task EncaminharDeNovoAsync(CandidataInscritaDeTeste candidata, Guid convocacao)
    {
        await using AsyncServiceScope escopo = candidata.Host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>()
            .InvokeAsync(new EncaminharConvocacaoAsBancas(candidata.Processo.Id, candidata.InscricaoId, convocacao));
    }

    [Fact]
    public async Task Enviar_DepoisDaMarcacaoManual_RespeitaHorarioOcupado()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        using HttpClient outra = await candidata.InscreverOutraPessoaAsync(candidata.Host);
        Guid outraInscricao = (await InscricaoPelaBordaDeTeste.LerAsync(outra, processo.Id)).GetProperty("id").GetGuid();
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        IReadOnlyList<Guid> convocacoes = await candidata.ConvocarAsync("AC", candidata.InscricaoId, outraInscricao);
        await EnviarAceitoAsync(candidata, convocacoes[0], await ETagAsync(candidata, convocacoes[0]));
        PedidosDaIndicacaoDeTeste pedidos = await IndicarParaMarcacaoAsync(candidata, bancas, convocacoes[0]);
        await MarcarManualmenteAsync(candidata, bancas, pedidos, convocacoes[0]);
        await MudarParaAutomaticoAsync(candidata, bancas.Bancas[0]);
        using HttpResponseMessage aberta = await candidata.AbrirAsync(convocacoes[1], Habilitacao, outra);
        string etag = (await aberta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eTag").GetString()!;
        using HttpResponseMessage enviada = await candidata.EnviarFormularioAsync(convocacoes[1], Habilitacao, new { }, etag, cliente: outra);
        enviada.StatusCode.Should().Be(HttpStatusCode.OK);
        (await bancas.AguardarEncaminhamentosAsync(convocacoes[1])).Should().ContainSingle();
        await ConferirHorariosSemSobreposicaoAsync(candidata, bancas.Bancas[0]);
    }

    private async Task<PedidosDaIndicacaoDeTeste> IndicarParaMarcacaoAsync(
        CandidataInscritaDeTeste candidata, ConvocadosParaAsBancasDeTeste bancas, Guid convocacao)
    {
        PedidosDaIndicacaoDeTeste pedidos = new(fixture);
        await ConcessoesDeTeste.ConcederPermissoesNaUnidadeAsync(fixture.Factory.Services, pedidos.Conta,
            UnidadesDeTeste.Cga.OrigemId, PermissaoSelecao.BancasIndicar.Codigo, PermissaoSelecao.SessoesDaBancaAgendar.Codigo);
        using HttpClient cliente = candidata.Host.CreateClient();
        string rota = await bancas.RotaDaChamadaAsync(convocacao);
        using HttpResponseMessage resposta = await pedidos.EnviarPorAsync(cliente, HttpMethod.Post, $"{rota}/indicacoes-de-banca",
            new { analiseId = bancas.Bancas[0], bancaId = bancas.Bancas[0], convocacaoIds = new[] { convocacao } }, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
        return pedidos;
    }

    private static Task<int> MudarParaAutomaticoAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DefinicaoDaFormaDeEncaminhamento anterior = await db.FormasDeEncaminhamento.SingleAsync(f => f.BancaId == banca);
        db.FormasDeEncaminhamento.Add(DefinicaoDaFormaDeEncaminhamento.Registrar(candidata.Processo.Id, banca,
            anterior.ComoFormaEmVigor(), FormaDeEncaminhamento.Automatica, new PessoaDaBanca("emissor", "unidade"),
            new DateTimeOffset(2026, 2, 5, 12, 0, 0, TimeSpan.Zero)));
        return await db.SaveChangesAsync();
    });

    private static async Task MarcarManualmenteAsync(CandidataInscritaDeTeste candidata,
        ConvocadosParaAsBancasDeTeste bancas, PedidosDaIndicacaoDeTeste pedidos, Guid convocacao)
    {
        string rotaDaChamada = await bancas.RotaDaChamadaAsync(convocacao);
        string rotaDaFase = ConvocadosParaAsBancasDeTeste.RotaDaFase(rotaDaChamada);
        Guid etapa = candidata.Processo.Etapas.Single(e => e.Bancas.Any(b => b.Id == bancas.Bancas[0])).Id;
        string rota = $"{rotaDaFase}/etapas/{etapa}/bancas/{bancas.Bancas[0]}/sessoes";
        Guid chamada = Guid.Parse(rotaDaChamada[(rotaDaChamada.LastIndexOf('/') + 1)..]);
        DateTimeOffset inicio = new(2026, 2, 11, 12, 0, 0, TimeSpan.Zero);
        using HttpClient cliente = candidata.Host.CreateClient();
        using HttpResponseMessage resposta = await pedidos.EnviarPorAsync(cliente, HttpMethod.Post, rota,
            new
            {
                chamadaId = chamada,
                inicio,
                termino = inicio.AddMinutes(30),
                local = (string?)null,
                participantes = new[] { new { convocacaoId = convocacao } }
            }, Guid.NewGuid().ToString());
        resposta.StatusCode.Should().Be(HttpStatusCode.Created, await resposta.Content.ReadAsStringAsync());
    }

    private static async Task ConferirHorariosSemSobreposicaoAsync(CandidataInscritaDeTeste candidata, Guid banca)
    {
        List<(DateTimeOffset Inicio, DateTimeOffset Fim)> horarios = await candidata.ConsultarAsync(async db =>
            (await db.SessoesDaBanca.Where(s => s.BancaId == banca).OrderBy(s => s.IniciaEm)
                .Select(s => new { s.IniciaEm, s.TerminaEm }).ToListAsync()).Select(s => (s.IniciaEm, s.TerminaEm)).ToList());
        horarios.Should().HaveCount(2);
        horarios[0].Inicio.Should().Be(new DateTimeOffset(2026, 2, 11, 12, 0, 0, TimeSpan.Zero));
        horarios[1].Inicio.Should().BeOnOrAfter(horarios[0].Fim);
    }

    [Fact]
    public async Task Encaminhar_DepoisDoEnvio_NaoRegistraDadosDaPessoa()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle();
        using LogsCapturados registros = new();
        WebApplicationFactory<HostAssemblyMarker> host = candidata.HostComServicos(servicos =>
            servicos.TrocarServicoDeTeste(ServiceDescriptor.Singleton<ILoggerFactory>(new FabricaCapturadora(registros))));
        await using AsyncServiceScope escopo = host.Services.CreateAsyncScope();
        await escopo.ServiceProvider.GetRequiredService<IMessageBus>().InvokeAsync(
            new EncaminharConvocacaoAsBancas(processo.Id, candidata.InscricaoId, convocacao));
        string texto = string.Join('\n', registros.Mensagens);
        texto.Should().Contain(convocacao.ToString()).And.NotContain(PersonasDeTeste.NomeFernandaDrumond)
            .And.NotContain(PersonasDeTeste.FernandaDrumond.Valor);
        Regex.IsMatch(texto, @"\bAC\b").Should().BeFalse();
    }

    [Fact]
    public async Task Enviar_EntrevistaNoModoManual_NaoMarcaSessao()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, candidata.Processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Manual);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await EncaminharDeNovoAsync(candidata, convocacao);
        (await candidata.ConsultarAsync(db => db.SessoesDaBanca.AnyAsync(s => s.BancaId == bancas.Bancas[0]))).Should().BeFalse();
        (await bancas.EncaminhamentosAsync(convocacao)).Should().BeEmpty();
    }

    [Fact]
    public async Task Enviar_EntrevistaAutomatica_ApareceNosAgendamentos()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        IListeningAgent agente = candidata.Host.Services.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://selecao_aviso_da_sessao/"))
            ?? throw new InvalidOperationException("O consumidor do aviso da sessão não foi encontrado.");
        IListeningAgent agenteDaFixture = fixture.Factory.Services.GetRequiredService<IWolverineRuntime>().Endpoints
            .FindListeningAgent(new Uri("postgresql://selecao_aviso_da_sessao/"))
            ?? throw new InvalidOperationException("O consumidor do aviso da sessão não foi encontrado.");
        await agente.StopAndDrainAsync();
        try
        {
            await agenteDaFixture.StopAndDrainAsync();
            await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
            (await bancas.AguardarEncaminhamentosAsync(convocacao)).Should().ContainSingle();
            await ConferirAgendamentosAsync(candidata);
            await ConferirReentregaAsync(candidata, bancas, convocacao);
        }
        finally
        {
            if (agenteDaFixture.Status != ListeningStatus.Accepting) await agenteDaFixture.StartAsync();
            if (agente.Status != ListeningStatus.Accepting) await agente.StartAsync();
        }
    }

    private static async Task ConferirReentregaAsync(CandidataInscritaDeTeste candidata, ConvocadosParaAsBancasDeTeste bancas, Guid convocacao)
    {
        Guid sessao = await candidata.ConsultarAsync(db => db.SessoesDaBanca
            .Where(s => s.BancaId == bancas.Bancas[0]).Select(s => s.Id).SingleAsync());
        Guid participacao = await candidata.ConsultarAsync(db => db.ParticipantesDaSessao
            .Where(p => p.SessaoId == sessao).Select(p => p.Id).SingleAsync());
        await EsperaPorCondicao.AguardarAsync(async _ => await ContarAvisosAsync(candidata, participacao) > 0,
            TimeSpan.FromSeconds(30), () => Task.FromResult("O aviso da sessão não chegou à fila."));
        int antes = await ContarAvisosAsync(candidata, participacao);
        antes.Should().Be(1);
        await EncaminharDeNovoAsync(candidata, convocacao);
        (await candidata.ConsultarAsync(db => db.SessoesDaBanca.Where(s => s.BancaId == bancas.Bancas[0])
            .Select(s => s.Id).SingleAsync())).Should().Be(sessao);
        (await ContarAvisosAsync(candidata, participacao)).Should().Be(antes);
    }

    private static Task<int> ContarAvisosAsync(CandidataInscritaDeTeste candidata, Guid participacao) => candidata.ConsultarAsync(db =>
        db.Database.SqlQuery<int>($"""
            SELECT count(DISTINCT id)::int AS "Value" FROM (
                SELECT id, body FROM wolverine.wolverine_outgoing_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_incoming_envelopes
                UNION ALL SELECT id, body FROM wolverine.wolverine_dead_letters
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao
                UNION ALL SELECT id, body FROM wolverine_queues.wolverine_queue_selecao_aviso_da_sessao_scheduled
            ) mensagens WHERE position(convert_to({participacao.ToString("D")}, 'UTF8') in body) > 0
            """).SingleAsync());

    private static async Task ConferirAgendamentosAsync(CandidataInscritaDeTeste candidata)
    {
        using HttpClient cliente = candidata.Host.CreateClient();
        using HttpResponseMessage resposta = await InscricaoPelaBordaDeTeste.EnviarAsync(cliente, HttpMethod.Get,
            $"/api/selecao/processos-seletivos/{candidata.Processo.Id}/inscricao/sessoes-da-banca", "sessao-da-inscricao", null, null, null);
        resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength().Should().Be(1);
    }

    private static Task<int> AbrirHorarioAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(async db =>
    {
        DateTimeOffset inicio = new(2026, 2, 11, 12, 0, 0, TimeSpan.Zero);
        PessoaDaBanca autora = new("emissor", "unidade");
        IdentidadeDaBanca identidade = await db.Set<IdentidadeDaBanca>().SingleAsync(b => b.Id == banca);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Alterar(new DadosDoCadastroDaBanca("Banca", null, [new(1, inicio, inicio.AddHours(2))]), autora, inicio.AddDays(-7))
            .IsSuccess.Should().BeTrue();
        db.CadastrosDasBancas.Add(cadastro);
        ParametrosDaEntrevista parametros = ParametrosDaEntrevista.Conferir(30, null, null, null, null).Value
            ?? throw new InvalidOperationException("Os parâmetros devem ser válidos.");
        db.DefinicoesDosParametrosDaEntrevista.Add(DefinicaoDosParametrosDaEntrevista.Registrar(
            candidata.Processo.Id, banca, null, parametros, autora, inicio.AddDays(-7)));
        return await db.SaveChangesAsync();
    });

    [Fact]
    public async Task Enviar_EntrevistaSemHorario_DeixaConvocacaoEsperando()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, candidata.Processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        Guid convocacao = await ConvocarNaAmplaAsync(candidata);
        await EnviarAceitoAsync(candidata, convocacao, await ETagAsync(candidata, convocacao));
        await EncaminharDeNovoAsync(candidata, convocacao);
        (await candidata.ConsultarAsync(db => db.SessoesDaBanca.AnyAsync(s => s.BancaId == bancas.Bancas[0]))).Should().BeFalse();
        (await bancas.EncaminhamentosAsync(convocacao)).Should().BeEmpty();
    }

    [Fact]
    public async Task Enviar_DuasPessoasAoMesmoTempo_MarcaHorariosDiferentes()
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
        await EnviarJuntasAsync(candidata, outra, convocacoes);
        (await bancas.AguardarEncaminhamentosAsync([.. convocacoes])).Should().HaveCount(2);
        (await candidata.ConsultarAsync(db => db.SessoesDaBanca.Where(s => s.BancaId == bancas.Bancas[0])
            .Select(s => s.IniciaEm).ToListAsync())).Distinct().Should().HaveCount(2);
    }

    private static async Task EnviarJuntasAsync(CandidataInscritaDeTeste candidata, HttpClient outra, IReadOnlyList<Guid> convocacoes)
    {
        string primeira = await ETagAsync(candidata, convocacoes[0]);
        using HttpResponseMessage aberta = await candidata.AbrirAsync(convocacoes[1], Habilitacao, outra);
        string segunda = (await aberta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eTag").GetString()
            ?? throw new InvalidOperationException("O formulário deve informar a revisão.");
        HttpResponseMessage[] respostas = await Task.WhenAll(candidata.EnviarFormularioAsync(convocacoes[0], Habilitacao, new { }, primeira),
            candidata.EnviarFormularioAsync(convocacoes[1], Habilitacao, new { }, segunda, cliente: outra));
        foreach (HttpResponseMessage resposta in respostas)
        {
            using (resposta) resposta.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Conferir_HorarioAbertoDepois_AtendeNaOrdemDosEnvios()
    {
        ProcessoSeletivo processo = ProcessoComEntrevista();
        await using CandidataInscritaDeTeste candidata = await CandidataInscritaDeTeste.CriarAsync(fixture, processo);
        using HttpClient outra = await candidata.InscreverOutraPessoaAsync(candidata.Host);
        Guid outraInscricao = (await InscricaoPelaBordaDeTeste.LerAsync(outra, processo.Id)).GetProperty("id").GetGuid();
        ConvocadosParaAsBancasDeTeste bancas = new(fixture, processo);
        await bancas.DesignarAsync(bancas.Bancas[0]);
        await bancas.DefinirModoAsync(FormaDeEncaminhamento.Automatica);
        IReadOnlyList<Guid> convocacoes = await candidata.ConvocarAsync("AC", candidata.InscricaoId, outraInscricao);
        await EnviarEmOrdemAsync(candidata, outra, convocacoes);
        (await bancas.EncaminhamentosAsync([.. convocacoes])).Should().BeEmpty();
        await AbrirHorarioAsync(candidata, bancas.Bancas[0]);
        await ConferirPendenciasAsync(candidata);
        (await bancas.AguardarEncaminhamentosAsync([.. convocacoes])).Should().HaveCount(2);
        (await ConvocacoesPorHorarioAsync(candidata, bancas.Bancas[0])).Should().Equal(convocacoes);
    }

    private static async Task EnviarEmOrdemAsync(CandidataInscritaDeTeste candidata, HttpClient outra, IReadOnlyList<Guid> convocacoes)
    {
        await EnviarAceitoAsync(candidata, convocacoes[0], await ETagAsync(candidata, convocacoes[0]));
        candidata.IrPara(new DateTimeOffset(2026, 2, 5, 12, 1, 0, TimeSpan.Zero));
        using HttpResponseMessage aberta = await candidata.AbrirAsync(convocacoes[1], Habilitacao, outra);
        string etag = (await aberta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("eTag").GetString()
            ?? throw new InvalidOperationException("O formulário deve informar a revisão.");
        using HttpResponseMessage enviada = await candidata.EnviarFormularioAsync(convocacoes[1], Habilitacao, new { }, etag, cliente: outra);
        enviada.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private static async Task ConferirPendenciasAsync(CandidataInscritaDeTeste candidata)
    {
        Guid? ultima = null;
        do
        {
            await using AsyncServiceScope escopo = candidata.Host.Services.CreateAsyncScope();
            ultima = (await escopo.ServiceProvider.GetRequiredService<ICommandBus>()
                .Send(new ConferirEncaminhamentosPendentesCommand(ultima))).UltimaConvocacaoId;
        }
        while (ultima is not null);
    }

    private static Task<List<Guid>> ConvocacoesPorHorarioAsync(CandidataInscritaDeTeste candidata, Guid banca) => candidata.ConsultarAsync(db =>
        (from sessao in db.SessoesDaBanca
         join participacao in db.ParticipantesDaSessao on sessao.Id equals participacao.SessaoId
         join avaliacao in db.AvaliacoesDaConvocacao on participacao.AvaliacaoId equals avaliacao.Id
         join encaminhamento in db.EncaminhamentosDaConvocacao on avaliacao.EncaminhamentoId equals encaminhamento.Id
         where sessao.BancaId == banca
         orderby sessao.IniciaEm
         select encaminhamento.ConvocacaoId).ToListAsync());

    private static ProcessoSeletivo ProcessoComEntrevista()
    {
        ProcessoSeletivo processo = ProcessoComBancasNaHabilitacaoDeTeste.Montar(nameof(Enviar_EntrevistaNoModoManual_NaoMarcaSessao), quantasBancas: 1);
        Guid id = ProcessoComBancasNaHabilitacaoDeTeste.Bancas(processo)[0];
        BancaDaEtapa banca = processo.Etapas.SelectMany(static e => e.Bancas).Single(b => b.Id == id);
        SessaoDaBanca sessao = SessaoDaBanca.Criar("VIDEOCONFERENCIA", null, "https://salas.example.org/banca", "banca").Value
            ?? throw new InvalidOperationException("A sessão deve ser válida.");
        banca.DeclararSessaoELiberacao(sessao, null);
        return processo;
    }

    private static async Task<Guid> ConvocarNaAmplaAsync(CandidataInscritaDeTeste candidata) =>
        (await candidata.ConvocarAsync("AC", candidata.InscricaoId))[0];
}
