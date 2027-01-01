namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

internal sealed class AgendaDoGoogle(IHttpClientFactory clientes, IAcessoAoGoogle acesso, ILogger<AgendaDoGoogle> logger) : IAgendaDoGoogle
{
    internal const string NomeDoCliente = "google-agenda";
    private const string Eventos = "calendars/primary/events";
    private const string Escopo = "https://www.googleapis.com/auth/calendar.events.owned";
    private const string Escrita = "?conferenceDataVersion=1&sendUpdates=none";
    private const string Atualizacao = "?conferenceDataVersion=1&sendUpdates=all";
    private static readonly JsonSerializerOptions SemCamposNulos = new(JsonSerializerDefaults.Web) { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };

    public async Task<RespostaDaAgenda> CriarOuRecuperarAsync(EventoAGravar evento, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Eventos + Escrita)
        {
            Content = JsonContent.Create(CorpoDaCriacao(evento), options: SemCamposNulos),
        };
        RespostaDaAgenda resposta = await EnviarAsync(pedido, "criar", ct).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.DeOutraOperacao)
        {
            return resposta;
        }

        return await RecuperarAsync(evento, ct).ConfigureAwait(false);
    }

    public Task<RespostaDaAgenda> ConsultarAsync(string eventoId, CancellationToken ct) =>
        ConsultarInternoAsync(eventoId, null, ct);

    public async Task<RespostaDaAgenda> AtualizarConvidadosAsync(string eventoId, IReadOnlyCollection<string> enderecos, CancellationToken ct)
    {
        JsonNode? json = null;
        using var leitura = new HttpRequestMessage(HttpMethod.Get, Caminho(eventoId));
        RespostaDaAgenda resposta = await EnviarAsync(leitura, "consultar", ct, aoLer: valor => json = valor).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.Concluida || ConvidadosDoEvento.Iguais(json, enderecos)) return resposta;
        using var pedido = new HttpRequestMessage(HttpMethod.Patch, Caminho(eventoId) + Atualizacao)
        {
            Content = JsonContent.Create(ConvidadosDoEvento.Montar(json, enderecos)),
        };
        pedido.Headers.TryAddWithoutValidation("If-Match", resposta.Evento!.ETag);
        return await EnviarAsync(pedido, "atualizar convidados", ct).ConfigureAwait(false);
    }

    public async Task<RespostaDaAgenda> MudarHorarioAsync(string eventoId, string etag, HorarioDoEvento horario, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Patch, Caminho(eventoId) + Atualizacao) { Content = JsonContent.Create(CorpoDoHorario(horario)) };
        pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        return await EnviarAsync(pedido, "mudar horário", ct).ConfigureAwait(false);
    }

    public async Task<RespostaDaAgenda> CancelarAsync(string eventoId, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Delete, Caminho(eventoId) + "?sendUpdates=all");
        return await EnviarAsync(pedido, "cancelar", ct).ConfigureAwait(false);
    }

    private static string Caminho(string eventoId) => $"{Eventos}/{Uri.EscapeDataString(eventoId)}";

    private static object CorpoDoHorario(HorarioDoEvento horario) => new
    {
        start = new { dateTime = horario.Inicio },
        end = new { dateTime = horario.Fim },
    };

    private static object CorpoDaCriacao(EventoAGravar evento) => new
    {
        id = evento.EventoId,
        description = evento.Descricao,
        start = new { dateTime = evento.Horario.Inicio },
        end = new { dateTime = evento.Horario.Fim },
        visibility = "private",
        guestsCanSeeOtherGuests = false,
        guestsCanInviteOthers = false,
        guestsCanModify = false,
        extendedProperties = new { @private = new { marcaDaOperacao = evento.MarcaDaOperacao } },
        conferenceData = new { createRequest = new { requestId = evento.EventoId, conferenceSolutionKey = new { type = "hangoutsMeet" } } },
    };

    private async Task<RespostaDaAgenda> RecuperarAsync(EventoAGravar evento, CancellationToken ct) =>
        await ConsultarInternoAsync(evento.EventoId, evento.MarcaDaOperacao, ct).ConfigureAwait(false);

    private async Task<RespostaDaAgenda> ConsultarInternoAsync(string eventoId, string? marca, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, Caminho(eventoId));
        return await EnviarAsync(pedido, "consultar", ct, marca).ConfigureAwait(false);
    }

    private async Task<RespostaDaAgenda> EnviarAsync(HttpRequestMessage pedido, string operacao, CancellationToken ct, string? marca = null, Action<JsonNode?>? aoLer = null)
    {
        var envio = new EnvioAoGoogle(clientes, acesso, logger, NomeDoCliente, Escopo);
        return await envio.EnviarAsync(pedido, operacao, FalhaDoAcesso, new(DesfechoDaAgenda.FalhaTemporaria),
            (resposta, prazo) => InterpretarAsync(resposta, pedido.Method, marca, aoLer, prazo), ct).ConfigureAwait(false);
    }

    private static RespostaDaAgenda FalhaDoAcesso(string? codigo) => new(codigo switch
    {
        AcessoAoGoogleErrorCodes.Desligado => DesfechoDaAgenda.IntegracaoDesligada,
        AcessoAoGoogleErrorCodes.NaoObtido => DesfechoDaAgenda.FalhaTemporaria,
        _ => DesfechoDaAgenda.FalhaDefinitiva,
    });

    private static async Task<RespostaDaAgenda> InterpretarAsync(HttpResponseMessage resposta, HttpMethod metodo, string? marca, Action<JsonNode?>? aoLer, CancellationToken ct)
    {
        if (!resposta.IsSuccessStatusCode)
        {
            return await InterpretarFalhaAsync(resposta, metodo, ct).ConfigureAwait(false);
        }

        if (metodo == HttpMethod.Delete)
        {
            return new(resposta.StatusCode == HttpStatusCode.NoContent ? DesfechoDaAgenda.Concluida : DesfechoDaAgenda.FalhaTemporaria);
        }

        JsonNode? json = await JsonNode.ParseAsync(await resposta.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        aoLer?.Invoke(json);
        return LeituraDoEvento.Interpretar(json, marca);
    }

    private static async Task<RespostaDaAgenda> InterpretarFalhaAsync(HttpResponseMessage resposta, HttpMethod metodo, CancellationToken ct)
    {
        int codigo = (int)resposta.StatusCode;
        if (codigo == 403 && await EnvioAoGoogle.LimiteDeUsoAsync(resposta, ct).ConfigureAwait(false)) return new(DesfechoDaAgenda.FalhaTemporaria);
        return ClassificarCodigo(codigo, metodo);
    }

    private static RespostaDaAgenda ClassificarCodigo(int codigo, HttpMethod metodo) => new(codigo switch
    {
        404 or 410 => DesfechoDaAgenda.Ausente,
        409 when metodo == HttpMethod.Post => DesfechoDaAgenda.DeOutraOperacao,
        412 => DesfechoDaAgenda.VersaoDivergente,
        408 or 429 or >= 500 and <= 599 => DesfechoDaAgenda.FalhaTemporaria,
        _ => DesfechoDaAgenda.FalhaDefinitiva,
    });

}
