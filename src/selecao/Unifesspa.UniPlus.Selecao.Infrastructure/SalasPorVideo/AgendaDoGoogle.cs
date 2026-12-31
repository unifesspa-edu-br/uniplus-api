namespace Unifesspa.UniPlus.Selecao.Infrastructure.SalasPorVideo;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Infrastructure.AcessoAoGoogle;

internal sealed partial class AgendaDoGoogle(IHttpClientFactory clientes, IAcessoAoGoogle acesso, ILogger<AgendaDoGoogle> logger) : IAgendaDoGoogle
{
    internal const string NomeDoCliente = "google-agenda";
    private const string Eventos = "calendars/primary/events";
    private const string Escopo = "https://www.googleapis.com/auth/calendar.events.owned";
    private const string Escrita = "?conferenceDataVersion=1&sendUpdates=none";

    public async Task<RespostaDaAgenda> CriarOuRecuperarAsync(EventoAGravar evento, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, Eventos + Escrita) { Content = JsonContent.Create(CorpoDaCriacao(evento)) };
        RespostaDaAgenda resposta = await EnviarAsync(pedido, "criar", ct).ConfigureAwait(false);
        if (resposta.Desfecho != DesfechoDaAgenda.DeOutraOperacao)
        {
            return resposta;
        }

        return await RecuperarAsync(evento, ct).ConfigureAwait(false);
    }

    public Task<RespostaDaAgenda> ConsultarAsync(string eventoId, CancellationToken ct) =>
        ConsultarInternoAsync(eventoId, null, ct);

    public async Task<RespostaDaAgenda> MudarHorarioAsync(string eventoId, string etag, HorarioDoEvento horario, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Patch, Caminho(eventoId) + Escrita) { Content = JsonContent.Create(CorpoDoHorario(horario)) };
        pedido.Headers.TryAddWithoutValidation("If-Match", etag);
        return await EnviarAsync(pedido, "mudar horário", ct).ConfigureAwait(false);
    }

    public async Task<RespostaDaAgenda> CancelarAsync(string eventoId, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Delete, Caminho(eventoId) + "?sendUpdates=none");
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
        start = new { dateTime = evento.Horario.Inicio },
        end = new { dateTime = evento.Horario.Fim },
        visibility = "private",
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

    private async Task<RespostaDaAgenda> EnviarAsync(HttpRequestMessage pedido, string operacao, CancellationToken ct, string? marca = null)
    {
        Result<string> token = await acesso.ObterTokenDeAcessoAsync([Escopo], ct).ConfigureAwait(false);
        if (token.IsFailure)
        {
            return FalhaDoAcesso(token.Error?.Code);
        }

        pedido.Options.Set(AutorizacaoNoEnvio.TokenDoPortador, token.Value!);
        return await EnviarComTokenAsync(pedido, operacao, marca, ct).ConfigureAwait(false);
    }

    private async Task<RespostaDaAgenda> EnviarComTokenAsync(HttpRequestMessage pedido, string operacao, string? marca, CancellationToken ct)
    {
        try
        {
            using HttpClient cliente = clientes.CreateClient(NomeDoCliente);
            using HttpResponseMessage resposta = await cliente.SendAsync(pedido, ct).ConfigureAwait(false);
            RegistrarResposta(logger, operacao, (int)resposta.StatusCode);
            return await InterpretarAsync(resposta, pedido.Method, marca, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or JsonException or InvalidOperationException or FormatException)
        {
            RegistrarExcecao(logger, operacao, ex.GetType().Name);
            return new(DesfechoDaAgenda.FalhaTemporaria);
        }
    }

    private static RespostaDaAgenda FalhaDoAcesso(string? codigo) => new(codigo switch
    {
        AcessoAoGoogleErrorCodes.Desligado => DesfechoDaAgenda.IntegracaoDesligada,
        AcessoAoGoogleErrorCodes.NaoObtido => DesfechoDaAgenda.FalhaTemporaria,
        _ => DesfechoDaAgenda.FalhaDefinitiva,
    });

    private static async Task<RespostaDaAgenda> InterpretarAsync(HttpResponseMessage resposta, HttpMethod metodo, string? marca, CancellationToken ct)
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
        return LeituraDoEvento.Interpretar(json, marca);
    }

    private static async Task<RespostaDaAgenda> InterpretarFalhaAsync(HttpResponseMessage resposta, HttpMethod metodo, CancellationToken ct)
    {
        int codigo = (int)resposta.StatusCode;
        if (codigo == 403 && await LimiteDeUsoAsync(resposta, ct).ConfigureAwait(false)) return new(DesfechoDaAgenda.FalhaTemporaria);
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

    private static async Task<bool> LimiteDeUsoAsync(HttpResponseMessage resposta, CancellationToken ct)
    {
        JsonNode? json = await JsonNode.ParseAsync(await resposta.Content.ReadAsStreamAsync(ct).ConfigureAwait(false), cancellationToken: ct).ConfigureAwait(false);
        return json?["error"]?["errors"] is JsonArray erros && erros.Any(e => e?["reason"]?.GetValue<string>() is "rateLimitExceeded" or "userRateLimitExceeded" or "quotaExceeded");
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Agenda do Google: {Operacao}, resposta HTTP {Codigo}.")]
    private static partial void RegistrarResposta(ILogger logger, string operacao, int codigo);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Agenda do Google: {Operacao}, falha {Tipo}.")]
    private static partial void RegistrarExcecao(ILogger logger, string operacao, string tipo);
}
