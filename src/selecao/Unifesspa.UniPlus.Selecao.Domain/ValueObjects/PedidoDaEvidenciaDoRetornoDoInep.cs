namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed record PedidoDaEvidenciaDoRetornoDoInep(
    Guid ProcessoSeletivoId, Guid EtapaProcessoId, JanelaDaInscricao PeriodoDaInscricao,
    DateTimeOffset Instante, IReadOnlyCollection<string> EdicoesCodigo, IReadOnlyCollection<Guid>? InscricaoIds = null);

public sealed record EvidenciasDaInscricaoDoInep(Guid InscricaoId, IReadOnlyList<EvidenciaDoRetornoDoInep> Evidencias);
