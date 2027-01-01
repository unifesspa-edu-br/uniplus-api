namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// Uma nota individual de uma inscrição numa etapa: uma área do ENEM com a nota e a situação do
/// candidato, vinda de importação ou decisão de recurso. Os registros não são alterados.
/// </summary>
public sealed class LancamentoDeNota : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public TipoDeOrigemDoLancamento TipoDeOrigem { get; private init; }

    public OrigemDeImportacaoDaNota? OrigemDeImportacao { get; private init; }

    public OrigemDeDecisaoDeRecursoDaNota? OrigemDeDecisao { get; private init; }

    public Guid InscricaoId { get; private init; }

    /// <summary>A etapa do lote, repetida aqui para o lançamento ser lido sem o lote.</summary>
    public Guid EtapaProcessoId { get; private init; }

    /// <summary>O código da área do ENEM.</summary>
    public string ItemCodigo { get; private init; } = null!;

    public decimal Nota { get; private init; }

    public SituacaoDaProvaNoEnem Situacao { get; private init; }

    // Construtor de materialização do EF Core.
    private LancamentoDeNota()
    {
    }

    private LancamentoDeNota(Guid id, OrigemDeDecisaoDeRecursoDaNota origem, Guid inscricaoId,
        Guid etapaProcessoId, string itemCodigo, decimal nota, SituacaoDaProvaNoEnem situacao)
    {
        Id = id;
        TipoDeOrigem = TipoDeOrigemDoLancamento.DecisaoDeRecurso;
        OrigemDeDecisao = origem;
        InscricaoId = inscricaoId;
        EtapaProcessoId = etapaProcessoId;
        ItemCodigo = itemCodigo;
        Nota = nota;
        Situacao = situacao;
    }

    public static LancamentoDeNota RegistrarPorDecisaoDeRecurso(
        Guid decisaoId, string edicaoCodigo, Guid inscricaoId, Guid etapaProcessoId,
        string itemCodigo, decimal nota, SituacaoDaProvaNoEnem situacao)
    {
        Guid id = Guid.CreateVersion7();
        OrigemDeDecisaoDeRecursoDaNota origem = OrigemDeDecisaoDeRecursoDaNota.Registrar(
            id, decisaoId, edicaoCodigo, inscricaoId, etapaProcessoId, itemCodigo);
        ConferirNotaESituacao(nota, situacao);
        return new LancamentoDeNota(id, origem, inscricaoId, etapaProcessoId, itemCodigo, nota, situacao);
    }

    public static LancamentoDeNota Registrar(
        Guid loteId,
        Guid inscricaoId,
        Guid etapaProcessoId,
        string itemCodigo,
        decimal nota,
        SituacaoDaProvaNoEnem situacao)
    {
        Guid id = Guid.CreateVersion7();
        OrigemDeImportacaoDaNota origem = OrigemDeImportacaoDaNota.Registrar(id, loteId, inscricaoId, etapaProcessoId, itemCodigo);
        ConferirNotaESituacao(nota, situacao);
        return new LancamentoDeNota
        {
            Id = id,
            TipoDeOrigem = TipoDeOrigemDoLancamento.Importacao,
            OrigemDeImportacao = origem,
            InscricaoId = inscricaoId,
            EtapaProcessoId = etapaProcessoId,
            ItemCodigo = itemCodigo,
            Nota = nota,
            Situacao = situacao,
        };
    }

    private static void ConferirNotaESituacao(decimal nota, SituacaoDaProvaNoEnem situacao)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(nota, 0m);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(nota, EscalaDaNotaDoEnem.Maxima);
        if (decimal.Round(nota, 4) != nota)
        {
            throw new ArgumentOutOfRangeException(nameof(nota), "A nota deve ter até quatro casas decimais.");
        }

        if (!Enum.IsDefined(situacao))
        {
            throw new ArgumentOutOfRangeException(nameof(situacao), "Situação da prova desconhecida.");
        }
    }
}
