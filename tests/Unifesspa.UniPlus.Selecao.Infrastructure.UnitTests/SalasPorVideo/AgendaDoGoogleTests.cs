namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using System.Net;
using System.Text;
using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

public sealed class AgendaDoGoogleTests
{
    private const string Id = "evento123";
    private const string Marca = "operacao123";
    private const string Evento = """{"etag":"\"versao\"","start":{"dateTime":"2026-12-31T10:00:00Z"},"end":{"dateTime":"2026-12-31T11:00:00Z"},"extendedProperties":{"private":{"marcaDaOperacao":"operacao123"}},"conferenceData":{"createRequest":{"status":{"statusCode":"pending"}}}}""";
    private static readonly HorarioDoEvento Horario = new(
        new DateTimeOffset(2026, 12, 31, 10, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 12, 31, 11, 0, 0, TimeSpan.Zero));

    [Fact]
    public async Task Criar_ComEvento_EnviaDadosSemConvidados()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        RespostaDaAgenda resposta = await teste.Agenda.CriarOuRecuperarAsync(new(Id, Marca, Horario), default);
        Assert.Equal(DesfechoDaAgenda.Concluida, resposta.Desfecho);
        Assert.Equal(HttpMethod.Post, teste.Manipulador.Metodos[0]);
        Assert.Equal("/calendar/v3/calendars/primary/events?conferenceDataVersion=1&sendUpdates=none", teste.Manipulador.Enderecos[0]);
        ConferirCorpoDaCriacao(teste.Manipulador.Corpos[0]);
        Assert.Equal("token", teste.Manipulador.Tokens[0]);
        Assert.Equal("Bearer token", teste.Manipulador.Autorizacoes[0]);
        Assert.Equal("https://www.googleapis.com/auth/calendar.events.owned", Assert.Single(Assert.Single(teste.Acesso.Escopos)));
    }

    private static void ConferirCorpoDaCriacao(string conteudo)
    {
        JsonNode corpo = JsonNode.Parse(conteudo)!;
        Assert.Equal(Id, (string?)corpo["id"]);
        Assert.Equal("private", (string?)corpo["visibility"]);
        Assert.Equal(Marca, (string?)corpo["extendedProperties"]?["private"]?["marcaDaOperacao"]);
        Assert.Equal(Id, (string?)corpo["conferenceData"]?["createRequest"]?["requestId"]);
        Assert.Equal("hangoutsMeet", (string?)corpo["conferenceData"]?["createRequest"]?["conferenceSolutionKey"]?["type"]);
        Assert.Null(corpo["attendees"]);
    }

    [Theory]
    [InlineData(true, DesfechoDaAgenda.Concluida)]
    [InlineData(false, DesfechoDaAgenda.DeOutraOperacao)]
    public async Task Criar_ComConflito_ConfereMarca(bool igual, DesfechoDaAgenda esperado)
    {
        using var teste = new Ambiente(HttpStatusCode.Conflict, "{}");
        teste.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, igual ? Evento : Evento.Replace(Marca, "outra", StringComparison.Ordinal)));
        RespostaDaAgenda resposta = await teste.Agenda.CriarOuRecuperarAsync(new(Id, Marca, Horario), default);
        Assert.Equal(esperado, resposta.Desfecho);
        Assert.Equal(HttpMethod.Get, teste.Manipulador.Metodos[1]);
        Assert.Equal("/calendar/v3/calendars/primary/events/" + Id, teste.Manipulador.Enderecos[1]);
    }

    [Fact]
    public async Task MudarHorario_ComVersao_EnviaSomenteHorario()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        await teste.Agenda.MudarHorarioAsync(Id, "\"versao\"", Horario, default);
        Assert.Equal(HttpMethod.Patch, teste.Manipulador.Metodos[0]);
        Assert.EndsWith("/" + Id + "?conferenceDataVersion=1&sendUpdates=none", teste.Manipulador.Enderecos[0]);
        Assert.Equal("\"versao\"", teste.Manipulador.Versoes[0]);
        JsonNode corpo = JsonNode.Parse(teste.Manipulador.Corpos[0])!;
        Assert.NotNull(corpo["start"]?["dateTime"]);
        Assert.NotNull(corpo["end"]?["dateTime"]);
        Assert.Null(corpo["attendees"]);
        Assert.Null(corpo["conferenceData"]);
    }

    [Fact]
    public async Task Cancelar_ComResposta204_ConcluiSemEvento()
    {
        using var teste = new Ambiente(HttpStatusCode.NoContent, "");
        RespostaDaAgenda resposta = await teste.Agenda.CancelarAsync(Id, default);
        Assert.Equal(DesfechoDaAgenda.Concluida, resposta.Desfecho);
        Assert.Null(resposta.Evento);
        Assert.Equal(HttpMethod.Delete, teste.Manipulador.Metodos[0]);
        Assert.EndsWith("/" + Id + "?sendUpdates=none", teste.Manipulador.Enderecos[0]);
    }

    [Theory]
    [InlineData(404, DesfechoDaAgenda.Ausente)]
    [InlineData(410, DesfechoDaAgenda.Ausente)]
    [InlineData(412, DesfechoDaAgenda.VersaoDivergente)]
    [InlineData(408, DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData(429, DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData(500, DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData(401, DesfechoDaAgenda.FalhaDefinitiva)]
    [InlineData(400, DesfechoDaAgenda.FalhaDefinitiva)]
    public async Task Consultar_ComRespostaDeErro_DevolveDesfecho(int codigo, DesfechoDaAgenda esperado)
    {
        using var teste = new Ambiente((HttpStatusCode)codigo, "{}");
        Assert.Equal(esperado, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Theory]
    [InlineData("rateLimitExceeded", DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData("userRateLimitExceeded", DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData("quotaExceeded", DesfechoDaAgenda.FalhaTemporaria)]
    [InlineData("forbidden", DesfechoDaAgenda.FalhaDefinitiva)]
    public async Task Consultar_Com403_ExaminaMotivo(string motivo, DesfechoDaAgenda esperado)
    {
        using var teste = new Ambiente(HttpStatusCode.Forbidden, "{\"error\":{\"errors\":[{\"reason\":\"" + motivo + "\"}]}}");
        Assert.Equal(esperado, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Theory]
    [InlineData("pending", SituacaoDaConferencia.Pendente)]
    [InlineData("failure", SituacaoDaConferencia.Falhou)]
    [InlineData("success", SituacaoDaConferencia.Pronta)]
    public async Task Consultar_ComConferencia_DevolveSituacao(string situacao, SituacaoDaConferencia esperado)
    {
        string json = Evento.Replace("\"pending\"", "\"" + situacao + "\"", StringComparison.Ordinal)
            .Replace("\"conferenceData\":{", "\"conferenceData\":{\"entryPoints\":[{\"entryPointType\":\"video\",\"uri\":\"https://meet.google.com/abc-defg-hij\"}],", StringComparison.Ordinal);
        using var teste = new Ambiente(HttpStatusCode.OK, json);
        EventoDoGoogle evento = (await teste.Agenda.ConsultarAsync(Id, default)).Evento!;
        Assert.Equal(esperado, evento.Conferencia);
        Assert.Equal(situacao == "success" ? "https://meet.google.com/abc-defg-hij" : null, evento.Link);
        Assert.DoesNotContain("versao", evento.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("meet.google", evento.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{}", SituacaoDaConferencia.Pendente)]
    [InlineData("{\"entryPoints\":[{\"entryPointType\":\"video\",\"uri\":\"https://meet.google.com/abc-defg-hij\"}]}", SituacaoDaConferencia.Pronta)]
    public async Task Consultar_SemEstadoDoPedido_UsaPresencaDoLink(string conferencia, SituacaoDaConferencia esperado)
    {
        JsonNode json = JsonNode.Parse(Evento)!;
        json["conferenceData"] = JsonNode.Parse(conferencia);
        using var teste = new Ambiente(HttpStatusCode.OK, json.ToJsonString());
        Assert.Equal(esperado, (await teste.Agenda.ConsultarAsync(Id, default)).Evento!.Conferencia);
    }

    [Fact]
    public async Task Consultar_ComEventoCancelado_DevolveAusencia()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, "{\"status\":\"cancelled\"}");
        Assert.Equal(DesfechoDaAgenda.Ausente, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Fact]
    public async Task Consultar_ComJsonInvalido_DevolveFalhaTemporaria()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, "{");
        Assert.Equal(DesfechoDaAgenda.FalhaTemporaria, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Fact]
    public async Task Consultar_ComFalhaDeRede_DevolveFalhaTemporaria()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        teste.Manipulador.Falha = new HttpRequestException("endereço reservado");
        Assert.Equal(DesfechoDaAgenda.FalhaTemporaria, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Fact]
    public async Task Consultar_ComCancelamentoDoChamador_PropagaCancelamento()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        using var cancelamento = new CancellationTokenSource();
        cancelamento.Cancel();
        teste.Manipulador.Falha = new OperationCanceledException();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => teste.Agenda.ConsultarAsync(Id, cancelamento.Token));
    }

    [Fact]
    public async Task Consultar_ComTempoEsgotado_DevolveFalhaTemporaria()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        teste.Manipulador.Falha = new OperationCanceledException();
        Assert.Equal(DesfechoDaAgenda.FalhaTemporaria, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
    }

    [Fact]
    public async Task Consultar_ComRespostaOuFalha_NaoRegistraIdentificadorNemLink()
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        await teste.Agenda.ConsultarAsync(Id, default);
        teste.Manipulador.Falha = new HttpRequestException("https://meet.google.com/segredo " + Id);
        await teste.Agenda.ConsultarAsync(Id, default);
        Assert.All(teste.Registros.Mensagens, mensagem =>
        {
            Assert.DoesNotContain(Id, mensagem, StringComparison.Ordinal);
            Assert.DoesNotContain("meet.google", mensagem, StringComparison.Ordinal);
        });
        Assert.Equal(2, teste.Registros.Mensagens.Count);
    }

    [Theory]
    [InlineData(AcessoAoGoogleErrorCodes.Desligado, DesfechoDaAgenda.IntegracaoDesligada)]
    [InlineData(AcessoAoGoogleErrorCodes.ConfiguracaoIncompleta, DesfechoDaAgenda.FalhaDefinitiva)]
    [InlineData(AcessoAoGoogleErrorCodes.Recusado, DesfechoDaAgenda.FalhaDefinitiva)]
    [InlineData(AcessoAoGoogleErrorCodes.NaoObtido, DesfechoDaAgenda.FalhaTemporaria)]
    public async Task Consultar_SemAcesso_NaoChamaRede(string codigo, DesfechoDaAgenda esperado)
    {
        using var teste = new Ambiente(HttpStatusCode.OK, Evento);
        teste.Acesso.Resposta = Result<string>.Failure(new(codigo, "erro"));
        Assert.Equal(esperado, (await teste.Agenda.ConsultarAsync(Id, default)).Desfecho);
        Assert.Empty(teste.Manipulador.Metodos);
    }

    private sealed class Ambiente : IDisposable
    {
        public Ambiente(HttpStatusCode codigo, string corpo)
        {
            Manipulador.Respostas.Enqueue((codigo, corpo));
            Cliente = new HttpClient(Manipulador) { BaseAddress = new Uri("https://www.googleapis.com/calendar/v3/") };
            IHttpClientFactory fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new AutorizacaoNoEnvio(Manipulador), false) { BaseAddress = Cliente.BaseAddress });
            Agenda = new AgendaDoGoogle(fabrica, Acesso, Registros);
        }
        public AcessoFalso Acesso { get; } = new();
        public Manipulador Manipulador { get; } = new();
        public Registro Registros { get; } = new();
        public HttpClient Cliente { get; }
        public AgendaDoGoogle Agenda { get; }
        public void Dispose() => Cliente.Dispose();
    }

    private sealed class AcessoFalso : IAcessoAoGoogle
    {
        public Result<string> Resposta { get; set; } = Result<string>.Success("token");
        public List<IReadOnlyCollection<string>> Escopos { get; } = [];

        public Task<Result<string>> ObterTokenDeAcessoAsync(IReadOnlyCollection<string> escopos, CancellationToken cancellationToken)
        {
            Escopos.Add(escopos);
            return Task.FromResult(Resposta);
        }
    }

    private sealed class Registro : ILogger<AgendaDoGoogle>
    {
        public List<string> Mensagens { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensagens.Add(formatter(state, exception));
    }

    private sealed class Manipulador : HttpMessageHandler
    {
        public Exception? Falha { get; set; }
        public Queue<(HttpStatusCode Codigo, string Corpo)> Respostas { get; } = new();
        public List<HttpMethod> Metodos { get; } = [];
        public List<string> Enderecos { get; } = [];
        public List<string> Corpos { get; } = [];
        public List<string?> Tokens { get; } = [];
        public List<string?> Autorizacoes { get; } = [];
        public List<string?> Versoes { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct)
        {
            if (Falha is not null) throw Falha;
            Metodos.Add(pedido.Method);
            Enderecos.Add(pedido.RequestUri!.PathAndQuery);
            Corpos.Add(pedido.Content is null ? "" : await pedido.Content.ReadAsStringAsync(ct));
            pedido.Options.TryGetValue(AutorizacaoNoEnvio.TokenDoPortador, out string? token);
            Tokens.Add(token);
            Autorizacoes.Add(pedido.Headers.Authorization?.ToString());
            Versoes.Add(pedido.Headers.TryGetValues("If-Match", out IEnumerable<string>? valores) ? valores.Single() : null);
            (HttpStatusCode codigo, string corpo) = Respostas.Dequeue();
            return new(codigo) { Content = new StringContent(corpo, Encoding.UTF8, "application/json") };
        }
    }
}
