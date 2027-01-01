namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

public interface IAgendaDoGoogle
{
    Task<RespostaDaAgenda> CriarOuRecuperarAsync(EventoAGravar evento, CancellationToken ct);
    Task<RespostaDaAgenda> ConsultarAsync(string eventoId, CancellationToken ct);
    /// <summary>A lista substitui os convidados; o Google avisa quem entra e sai. Lista igual não envia nada.</summary>
    Task<RespostaDaAgenda> AtualizarConvidadosAsync(string eventoId, IReadOnlyCollection<string> enderecos, CancellationToken ct);
    Task<RespostaDaAgenda> MudarHorarioAsync(string eventoId, string etag, HorarioDoEvento horario, CancellationToken ct);
    Task<RespostaDaAgenda> CancelarAsync(string eventoId, CancellationToken ct);
}

public sealed record EventoAGravar(string EventoId, string MarcaDaOperacao, HorarioDoEvento Horario, string? Descricao = null)
{
    public override string ToString() => nameof(EventoAGravar);
}

public sealed record HorarioDoEvento(DateTimeOffset Inicio, DateTimeOffset Fim);

public enum DesfechoDaAgenda
{
    Concluida, Ausente, VersaoDivergente, DeOutraOperacao, FalhaTemporaria, FalhaDefinitiva, IntegracaoDesligada,
}

public sealed record RespostaDaAgenda(DesfechoDaAgenda Desfecho, EventoDoGoogle? Evento = null);

public sealed record EventoDoGoogle(string ETag, HorarioDoEvento Horario, SituacaoDaConferencia Conferencia, string? Link)
{
    public override string ToString() => nameof(EventoDoGoogle);
}

public enum SituacaoDaConferencia
{
    Pendente, Falhou, Pronta,
}
