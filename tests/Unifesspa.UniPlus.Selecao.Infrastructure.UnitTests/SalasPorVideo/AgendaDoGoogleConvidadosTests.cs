namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.SalasPorVideo;

using System.Net;
using System.Text.Json.Nodes;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;
using Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

public sealed class AgendaDoGoogleConvidadosTests
{
    private const string A = "primeiro@example.test";
    private const string B = "segundo@example.test";
    private const string C = "terceiro@example.test";
    private const string Evento = """{"etag":"\"versao\"","start":{"dateTime":"2026-12-31T10:00:00Z"},"end":{"dateTime":"2026-12-31T11:00:00Z"}}""";

    [Fact]
    public async Task Atualizar_ListaIgualEmOutraOrdemENaOutraCaixa_NaoEnviaAlteracao()
    {
        using var ambiente = new Ambiente(ComConvidados("""[{"email":"primeiro@example.test"},{"email":"segundo@example.test"}]"""));
        RespostaDaAgenda resposta = await ambiente.Agenda.AtualizarConvidadosAsync("evento", ["SEGUNDO@example.test", A, A], default);
        Assert.Equal(DesfechoDaAgenda.Concluida, resposta.Desfecho);
        Assert.Equal(HttpMethod.Get, Assert.Single(ambiente.Manipulador.Metodos));
    }

    [Fact]
    public async Task Atualizar_ComEntradaESaida_PreservaRespostaEEnviaVersao()
    {
        using var ambiente = new Ambiente(ComConvidados("""[{"email":"primeiro@example.test","responseStatus":"accepted"},{"email":"segundo@example.test"}]"""));
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Evento));
        await ambiente.Agenda.AtualizarConvidadosAsync("evento", [A, C, C], default);
        Assert.Equal(HttpMethod.Patch, ambiente.Manipulador.Metodos[1]);
        Assert.EndsWith("/evento?conferenceDataVersion=1&sendUpdates=all", ambiente.Manipulador.Enderecos[1]);
        Assert.Equal("\"versao\"", ambiente.Manipulador.Versoes[1]);
        JsonNode esperado = JsonNode.Parse("""{"attendees":[{"email":"primeiro@example.test","responseStatus":"accepted"},{"email":"terceiro@example.test"}],"guestsCanSeeOtherGuests":false,"guestsCanInviteOthers":false,"guestsCanModify":false}""")!;
        Assert.True(JsonNode.DeepEquals(esperado, JsonNode.Parse(ambiente.Manipulador.Corpos[1])));
    }

    [Fact]
    public async Task Atualizar_ListaVazia_RetiraConvidadosEPreservaOrganizador()
    {
        using var ambiente = new Ambiente(ComConvidados("""[{"email":"primeiro@example.test"},{"email":"segundo@example.test","organizer":true},{"email":"terceiro@example.test","self":true}]"""));
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Evento));
        await ambiente.Agenda.AtualizarConvidadosAsync("evento", [], default);
        JsonNode? convidados = JsonNode.Parse(ambiente.Manipulador.Corpos[1])?["attendees"];
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""[{"email":"segundo@example.test","organizer":true},{"email":"terceiro@example.test","self":true}]"""), convidados));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, DesfechoDaAgenda.Ausente)]
    [InlineData(HttpStatusCode.ServiceUnavailable, DesfechoDaAgenda.FalhaTemporaria)]
    public async Task Atualizar_LeituraNaoConcluida_DevolveDesfecho(HttpStatusCode codigo, DesfechoDaAgenda esperado)
    {
        using var ambiente = new Ambiente("{}", codigo);
        Assert.Equal(esperado, (await ambiente.Agenda.AtualizarConvidadosAsync("evento", [A], default)).Desfecho);
        Assert.Single(ambiente.Manipulador.Metodos);
    }

    [Fact]
    public async Task Atualizar_ComVersaoDivergente_NaoRepete()
    {
        using var ambiente = new Ambiente(Evento);
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.PreconditionFailed, "{}"));
        Assert.Equal(DesfechoDaAgenda.VersaoDivergente, (await ambiente.Agenda.AtualizarConvidadosAsync("evento", [A], default)).Desfecho);
        Assert.Equal(2, ambiente.Manipulador.Metodos.Count);
    }

    [Fact]
    public async Task Atualizar_IntegracaoDesligada_NaoEnviaPedido()
    {
        using var ambiente = new Ambiente(Evento);
        ambiente.Acesso.Resposta = Result<string>.Failure(new(AcessoAoGoogleErrorCodes.Desligado, "desligada"));
        Assert.Equal(DesfechoDaAgenda.IntegracaoDesligada, (await ambiente.Agenda.AtualizarConvidadosAsync("evento", [A], default)).Desfecho);
        Assert.Empty(ambiente.Manipulador.Metodos);
    }

    [Fact]
    public async Task Atualizar_ComConvidados_NaoRegistraEnderecos()
    {
        using var ambiente = new Ambiente(ComConvidados("""[{"email":"segundo@example.test"}]"""));
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.OK, Evento));
        await ambiente.Agenda.AtualizarConvidadosAsync("evento", [A], default);
        Assert.NotEmpty(ambiente.Registros.Mensagens);
        Assert.All(ambiente.Registros.Mensagens, mensagem => { Assert.DoesNotContain(A, mensagem, StringComparison.Ordinal); Assert.DoesNotContain(B, mensagem, StringComparison.Ordinal); });
    }

    [Fact]
    public async Task Criar_ComEvento_RestringeConvidadosESemAviso()
    {
        using var ambiente = new Ambiente(Evento);
        await ambiente.Agenda.CriarOuRecuperarAsync(new("evento", "marca", Horario()), default);
        Assert.EndsWith("sendUpdates=none", ambiente.Manipulador.Enderecos[0]);
        JsonNode? corpo = JsonNode.Parse(ambiente.Manipulador.Corpos[0]);
        Assert.False((bool)corpo!["guestsCanSeeOtherGuests"]!);
        Assert.False((bool)corpo["guestsCanInviteOthers"]!);
        Assert.False((bool)corpo["guestsCanModify"]!);
    }

    [Fact]
    public async Task MudarHorarioECancelar_ComEvento_AvisamConvidados()
    {
        using var ambiente = new Ambiente(Evento);
        ambiente.Manipulador.Respostas.Enqueue((HttpStatusCode.NoContent, ""));
        await ambiente.Agenda.MudarHorarioAsync("evento", "\"versao\"", Horario(), default);
        await ambiente.Agenda.CancelarAsync("evento", default);
        Assert.All(ambiente.Manipulador.Enderecos, endereco => Assert.EndsWith("sendUpdates=all", endereco));
    }

    private static HorarioDoEvento Horario() => new(new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero), new(2026, 12, 31, 11, 0, 0, TimeSpan.Zero));

    private static string ComConvidados(string convidados)
    {
        JsonNode json = JsonNode.Parse(Evento)!;
        json["attendees"] = JsonNode.Parse(convidados);
        return json.ToJsonString();
    }

    private sealed class Ambiente : IDisposable
    {
        public Ambiente(string corpo, HttpStatusCode codigo = HttpStatusCode.OK)
        {
            Manipulador.Respostas.Enqueue((codigo, corpo));
            IHttpClientFactory fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(new AutorizacaoNoEnvio(Manipulador), false) { BaseAddress = new Uri("https://www.googleapis.com/calendar/v3/") });
            Agenda = new AgendaDoGoogle(fabrica, Acesso, Registros);
        }
        public AcessoFalso Acesso { get; } = new();
        public Manipulador Manipulador { get; } = new();
        public Registro<AgendaDoGoogle> Registros { get; } = new();
        public AgendaDoGoogle Agenda { get; }
        public void Dispose() => Manipulador.Dispose();
    }
}
