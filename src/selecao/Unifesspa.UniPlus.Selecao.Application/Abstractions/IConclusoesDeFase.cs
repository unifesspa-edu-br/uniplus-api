namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record ConclusaoDeFase(Guid VersaoConfiguracaoId, DateTimeOffset ConcluidaEm, OrigemDaConclusaoDeFase Origem);

public interface IConclusoesDeFase
{
    public const string NomeDaChavePrimaria = "pk_conclusoes_de_fase";

    Task<ConclusaoDeFase?> ObterAsync(Guid inscricaoId, ChaveLocal faseChave, CancellationToken cancellationToken = default);

    Task AdicionarSeAusenteAsync(Guid inscricaoId, ChaveLocal faseChave, ConclusaoDeFase conclusao, CancellationToken cancellationToken = default);
}
