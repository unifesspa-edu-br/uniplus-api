namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Registra a importação de origem de um lançamento de nota.</summary>
public sealed class OrigemDeImportacaoDaNota : IForensicEntity
{
    public Guid LancamentoId { get; private init; }

    Guid IIdentificavel.Id => LancamentoId;

    public TipoDeOrigemDoLancamento TipoDeOrigem { get; private init; } = TipoDeOrigemDoLancamento.Importacao;

    public Guid LoteId { get; private init; }

    public Guid InscricaoId { get; private init; }

    public Guid EtapaProcessoId { get; private init; }

    public string ItemCodigo { get; private init; } = null!;

    private OrigemDeImportacaoDaNota()
    {
    }

    public static OrigemDeImportacaoDaNota Registrar(Guid lancamentoId, Guid loteId, Guid inscricaoId, Guid etapaProcessoId, string itemCodigo)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(lancamentoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(loteId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        ConferirItem(itemCodigo);

        return new OrigemDeImportacaoDaNota
        {
            LancamentoId = lancamentoId,
            LoteId = loteId,
            InscricaoId = inscricaoId,
            EtapaProcessoId = etapaProcessoId,
            ItemCodigo = itemCodigo,
        };
    }

    private static void ConferirItem(string itemCodigo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemCodigo);
        if (!AreaDoEnem.Todas.Contains(itemCodigo))
        {
            throw new ArgumentException("O item do lançamento deve ser uma das cinco áreas do ENEM.", nameof(itemCodigo));
        }
    }
}
