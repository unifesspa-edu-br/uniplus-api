namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

public interface ISalasDoGoogle
{
    Task<RespostaDaSala> LocalizarAsync(string link, CancellationToken ct);
    Task<RespostaDaSala> ConsultarAsync(string nomeDaSala, CancellationToken ct);
    Task<RespostaDaSala> RestringirAsync(string nomeDaSala, CancellationToken ct);
    Task<RespostaDaSala> DefinirGravacaoAsync(string nomeDaSala, bool ligada, CancellationToken ct);
}

public enum DesfechoDaSala { Concluida, Ausente, FalhaTemporaria, FalhaDefinitiva, IntegracaoDesligada }

public sealed record RespostaDaSala(DesfechoDaSala Desfecho, SalaDoGoogle? Sala = null);

public sealed record SalaDoGoogle(string Nome, bool Restrita, bool? GravacaoLigada)
{
    public override string ToString() => nameof(SalaDoGoogle);
}
