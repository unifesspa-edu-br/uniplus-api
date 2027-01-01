namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Cadastros;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A nota de uma área do ENEM informada em uma proposta.</summary>
public sealed class NotaDaProposta : IForensicEntity
{
    public const int DigitosDaNota = 8;
    public const int CasasDaNota = 4;

    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid PropostaId { get; private init; }
    public string EdicaoCodigo { get; private init; } = null!;
    public string AreaCodigo { get; private init; } = null!;
    public decimal Nota { get; private init; }
    public SituacaoDaProvaNoEnem Situacao { get; private init; }

    private NotaDaProposta() { }

    public static NotaDaProposta Criar(Guid propostaId, string edicaoCodigo, AreaDaAvaliacao area)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(propostaId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(edicaoCodigo);
        ArgumentNullException.ThrowIfNull(area);
        Conferir(area);
        return new()
        {
            PropostaId = propostaId,
            EdicaoCodigo = edicaoCodigo,
            AreaCodigo = area.AreaCodigo,
            Nota = area.Nota,
            Situacao = area.Situacao
        };
    }

    private static void Conferir(AreaDaAvaliacao area)
    {
        if (!AreaValida(area.AreaCodigo)) throw new ArgumentException("Área do ENEM desconhecida.", nameof(area));
        if (!ValorValido(area.Nota))
            throw new ArgumentException("Nota fora da faixa ou da precisão permitida.", nameof(area));
        if (!SituacaoValida(area.Situacao)) throw new ArgumentException("Situação da prova desconhecida.", nameof(area));
        if (!NotaCompativelComSituacao(area.Nota, area.Situacao))
            throw new ArgumentException("A nota da prova não corresponde à situação informada.", nameof(area));
    }

    internal static bool AreaValida(string? codigo) => AreaDoEnem.Todas.Contains(codigo, StringComparer.Ordinal);
    internal static bool ValorValido(decimal? nota) => nota is >= 0 and <= EscalaDaNotaDoEnem.Maxima &&
        PrecisaoDecimal.CabePeloValor(nota.Value, DigitosDaNota, CasasDaNota);
    internal static bool SituacaoValida(SituacaoDaProvaNoEnem? situacao) => situacao is { } valor && Enum.IsDefined(valor);
    internal static bool NotaCompativelComSituacao(decimal? nota, SituacaoDaProvaNoEnem? situacao) =>
        situacao != SituacaoDaProvaNoEnem.Ausente || nota == 0;
}
