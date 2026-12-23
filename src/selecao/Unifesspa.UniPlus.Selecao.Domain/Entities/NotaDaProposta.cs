namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A nota do ENEM que a proposta corrige, de uma área em uma edição.</summary>
public sealed class NotaDaProposta : IForensicEntity
{
    public const int DigitosDaNota = 7;
    public const int CasasDaNota = 3;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public string EdicaoCodigo { get; private init; } = null!;
    public string AreaCodigo { get; private init; } = null!;
    public decimal Nota { get; private init; }
    public SituacaoDaProvaNoEnem Situacao { get; private init; }

    private NotaDaProposta() { }

    public static NotaDaProposta Criar(Guid propostaId, EdicaoDoEnemDaNota edicao, AreaDaAvaliacao area)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(edicao);
        ArgumentNullException.ThrowIfNull(area);
        ExigirNotaPossivel(area);
        return new()
        {
            PropostaId = propostaId,
            EdicaoCodigo = edicao.Codigo,
            AreaCodigo = area.AreaCodigo,
            Nota = area.Nota,
            Situacao = area.Situacao,
        };
    }

    internal static bool ValorValido(decimal nota) =>
        nota is >= 0 and <= LancamentoDeNota.NotaMaxima && PrecisaoDecimal.CabePeloValor(nota, DigitosDaNota, CasasDaNota);

    internal static bool ProvaAusenteComNota(decimal nota, SituacaoDaProvaNoEnem situacao) =>
        situacao == SituacaoDaProvaNoEnem.Ausente && nota != 0;

    // As mensagens não citam a nota nem a situação, que são dado pessoal.
    private static void ExigirNotaPossivel(AreaDaAvaliacao area)
    {
        if (!AreaDoEnem.Todas.Contains(area.AreaCodigo, StringComparer.Ordinal)) { throw new ArgumentException("Área do ENEM desconhecida.", nameof(area)); }
        if (!ValorValido(area.Nota)) { throw new ArgumentOutOfRangeException(nameof(area), "A nota está fora da faixa ou da precisão."); }
        if (!Enum.IsDefined(area.Situacao)) { throw new ArgumentOutOfRangeException(nameof(area), "Situação da prova desconhecida."); }
        if (ProvaAusenteComNota(area.Nota, area.Situacao)) { throw new ArgumentException("A nota de prova com falta deve ser zero.", nameof(area)); }
    }
}
