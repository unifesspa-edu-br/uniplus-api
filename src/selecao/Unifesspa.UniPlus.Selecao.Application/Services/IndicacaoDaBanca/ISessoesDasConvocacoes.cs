namespace Unifesspa.UniPlus.Selecao.Application.Services.IndicacaoDaBanca;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Uma sessão futura e a convocação que participa dela.</summary>
public sealed record SessaoDaConvocacao(Guid ConvocacaoId, SessaoAgendada Sessao);

/// <summary>Lê as sessões futuras das convocações informadas.</summary>
public interface ISessoesDasConvocacoes
{
    /// <summary>As participações vigentes em sessões futuras de videoconferência.</summary>
    Task<IReadOnlyList<SessaoDaConvocacao>> LerAsync(Guid processoId, IReadOnlyCollection<Guid> convocacaoIds,
        DateTimeOffset instante, CancellationToken cancellationToken);
}
