namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Registra a decisão de recurso que originou um lançamento de nota.</summary>
public sealed class OrigemDeDecisaoDeRecursoDaNota : IForensicEntity
{
    public Guid LancamentoId { get; private init; }
    Guid IIdentificavel.Id => LancamentoId;
    public TipoDeOrigemDoLancamento TipoDeOrigem { get; private init; } = TipoDeOrigemDoLancamento.DecisaoDeRecurso;
    public Guid DecisaoId { get; private init; }
    public string EdicaoCodigo { get; private init; } = null!;
    public Guid InscricaoId { get; private init; }
    public Guid EtapaProcessoId { get; private init; }
    public string ItemCodigo { get; private init; } = null!;

    private OrigemDeDecisaoDeRecursoDaNota() { }

    public static OrigemDeDecisaoDeRecursoDaNota Registrar(
        Guid lancamentoId, Guid decisaoId, string edicaoCodigo, Guid inscricaoId, Guid etapaProcessoId, string itemCodigo)
    {
        ExigirIdentificadoresDaDecisao(lancamentoId, decisaoId);
        ArgumentException.ThrowIfNullOrWhiteSpace(edicaoCodigo);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        ExigirAreaDoEnem(itemCodigo);
        return new OrigemDeDecisaoDeRecursoDaNota
        {
            LancamentoId = lancamentoId,
            DecisaoId = decisaoId,
            EdicaoCodigo = edicaoCodigo,
            InscricaoId = inscricaoId,
            EtapaProcessoId = etapaProcessoId,
            ItemCodigo = itemCodigo
        };
    }

    private static void ExigirIdentificadoresDaDecisao(Guid lancamentoId, Guid decisaoId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(lancamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(decisaoId, Guid.Empty);
    }

    private static void ExigirAreaDoEnem(string itemCodigo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemCodigo);
        if (!AreaDoEnem.Todas.Contains(itemCodigo))
            throw new ArgumentException("O item do lançamento deve ser uma das cinco áreas do ENEM.", nameof(itemCodigo));
    }
}
