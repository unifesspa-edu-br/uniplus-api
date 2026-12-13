namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ConclusaoDeFase(Guid VersaoConfiguracaoId, DateTimeOffset ConcluidaEm, OrigemDaConclusaoDeFase Origem);

public interface IConclusoesDeFase
{
    Task<ConclusaoDeFase?> ObterAsync(Guid inscricaoId, ChaveLocal faseChave, CancellationToken cancellationToken = default);

    Task AdicionarSeAusenteAsync(Guid inscricaoId, ChaveLocal faseChave, ConclusaoDeFase conclusao, CancellationToken cancellationToken = default);
}
