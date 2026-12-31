namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using System.Collections.Concurrent;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;

internal sealed class GoogleDasSalasDeTeste : IAgendaDoGoogle, ISalasDoGoogle
{
    private readonly ConcurrentDictionary<string, EventoAGravar> _eventos = new();
    private readonly ConcurrentDictionary<string, IReadOnlyCollection<string>> _convidados = new();
    private readonly ConcurrentDictionary<string, bool> _gravacoes = new();
    private readonly ConcurrentQueue<string> _cancelados = new();
    private readonly ConcurrentQueue<string> _criacoes = new();
    private TaskCompletionSource _entrada = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private TaskCompletionSource _liberacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _reter;

    internal Func<Task>? DuranteAChamada { get; set; }
    internal IReadOnlyCollection<string> Eventos => _eventos.Keys.ToArray();
    internal IReadOnlyDictionary<string, IReadOnlyCollection<string>> Convidados => _convidados;
    internal IReadOnlyCollection<string> Cancelados => _cancelados.ToArray();
    internal IReadOnlyCollection<string> Criacoes => _criacoes.ToArray();
    internal Task Entrada => _entrada.Task;
    internal void Reter() => Interlocked.Exchange(ref _reter, 1);
    internal void Liberar() => _liberacao.TrySetResult();
    internal static string Link(string eventoId) => $"https://meet.google.com/{eventoId}";

    internal void Limpar()
    {
        _eventos.Clear();
        _convidados.Clear();
        _gravacoes.Clear();
        _cancelados.Clear();
        _criacoes.Clear();
        _entrada = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _liberacao = new(TaskCreationOptions.RunContinuationsAsynchronously);
        DuranteAChamada = null;
        Interlocked.Exchange(ref _reter, 0);
    }

    public async Task<RespostaDaAgenda> CriarOuRecuperarAsync(EventoAGravar evento, CancellationToken ct)
    {
        await ObservarAsync();
        _criacoes.Enqueue(evento.EventoId);
        if (Interlocked.Exchange(ref _reter, 0) == 1)
        {
            _entrada.TrySetResult();
            await _liberacao.Task.WaitAsync(ct);
        }
        _eventos.TryAdd(evento.EventoId, evento);
        return Resposta(evento);
    }

    public async Task<RespostaDaAgenda> ConsultarAsync(string eventoId, CancellationToken ct)
    {
        await ObservarAsync();
        return _eventos.TryGetValue(eventoId, out EventoAGravar? evento) ? Resposta(evento) : new(DesfechoDaAgenda.Ausente);
    }

    public async Task<RespostaDaAgenda> AtualizarConvidadosAsync(string eventoId, IReadOnlyCollection<string> enderecos, CancellationToken ct)
    {
        RespostaDaAgenda resposta = await ConsultarAsync(eventoId, ct);
        if (resposta.Desfecho == DesfechoDaAgenda.Concluida) _convidados[eventoId] = enderecos.ToArray();
        return resposta;
    }

    public async Task<RespostaDaAgenda> MudarHorarioAsync(string eventoId, string etag, HorarioDoEvento horario, CancellationToken ct)
    {
        await ObservarAsync();
        EventoAGravar evento = _eventos[eventoId] with { Horario = horario };
        _eventos[eventoId] = evento;
        return Resposta(evento);
    }

    public async Task<RespostaDaAgenda> CancelarAsync(string eventoId, CancellationToken ct)
    {
        await ObservarAsync();
        _cancelados.Enqueue(eventoId);
        return new(DesfechoDaAgenda.Concluida);
    }

    public Task<RespostaDaSala> LocalizarAsync(string link, CancellationToken ct) => SalaAsync(link);
    Task<RespostaDaSala> ISalasDoGoogle.ConsultarAsync(string nomeDaSala, CancellationToken ct) => SalaAsync(nomeDaSala);
    public Task<RespostaDaSala> RestringirAsync(string nomeDaSala, CancellationToken ct) => SalaAsync(nomeDaSala);

    public Task<RespostaDaSala> DefinirGravacaoAsync(string nomeDaSala, bool ligada, CancellationToken ct)
    {
        _gravacoes[nomeDaSala] = ligada;
        return SalaAsync(nomeDaSala);
    }

    private async Task<RespostaDaSala> SalaAsync(string nome)
    {
        await ObservarAsync();
        return new(DesfechoDaSala.Concluida, new SalaDoGoogle(nome, true, _gravacoes.GetValueOrDefault(nome)));
    }

    private Task ObservarAsync() => DuranteAChamada?.Invoke() ?? Task.CompletedTask;

    private static RespostaDaAgenda Resposta(EventoAGravar evento) => new(DesfechoDaAgenda.Concluida,
        new EventoDoGoogle("versao", evento.Horario, SituacaoDaConferencia.Pronta, Link(evento.EventoId)));
}
