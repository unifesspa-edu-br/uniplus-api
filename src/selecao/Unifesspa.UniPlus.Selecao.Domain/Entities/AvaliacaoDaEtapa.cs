namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A nota da etapa de uma inscrição numa oferta de curso que ela concorre, apurada pelos pesos do
/// grupo de área. Na importação pode faltar nota; a situação diz o motivo, e a falta nunca vira zero.
/// </summary>
/// <remarks>
/// Registro imutável. Na importação as áreas ficam nos lançamentos; no recurso ficam na avaliação.
/// </remarks>
public sealed class AvaliacaoDaEtapa : IForensicEntity
{
    public const decimal NotaMaxima = 1000m;

    private static readonly JsonSerializerOptions OpcoesDasAreas = OpcoesJsonDeDocumento.Criar(new());

    public Guid Id { get; private init; } = Guid.CreateVersion7();

    public Guid? LoteId { get; private init; }

    public Guid? DecisaoId { get; private init; }

    public string? EdicaoCodigo { get; private init; }

    public string? AreasDaReapuracao { get; private init; }

    /// <summary>A etapa avaliada, igual à etapa da importação quando houver lote.</summary>
    public Guid EtapaProcessoId { get; private init; }

    public Guid InscricaoId { get; private init; }

    /// <summary>A oferta de curso concorrida, guardada por valor: pertence à configuração do processo.</summary>
    public Guid OfertaCursoId { get; private init; }

    /// <summary>O código do grupo de área cujos pesos apuraram a nota.</summary>
    public string GrupoAreaEnemCodigo { get; private init; } = null!;

    public SituacaoDaAvaliacao Situacao { get; private init; }

    /// <summary>Sem arredondamento; nula quando a situação não é <see cref="SituacaoDaAvaliacao.Apurada"/>.</summary>
    public decimal? Nota { get; private init; }

    public decimal? SomaPonderada { get; private init; }

    public decimal? SomaDosPesos { get; private init; }

    // Construtor de materialização do EF Core.
    private AvaliacaoDaEtapa()
    {
    }

    private AvaliacaoDaEtapa(Guid decisaoId, string edicaoCodigo, Guid inscricaoId, Guid etapaProcessoId,
        Guid ofertaCursoId, string grupoAreaEnemCodigo, ResultadoDaReapuracaoDoEnem resultado)
    {
        MediaPonderada media = resultado.Media!;
        DecisaoId = decisaoId;
        EdicaoCodigo = edicaoCodigo;
        InscricaoId = inscricaoId;
        EtapaProcessoId = etapaProcessoId;
        OfertaCursoId = ofertaCursoId;
        GrupoAreaEnemCodigo = grupoAreaEnemCodigo;
        Situacao = SituacaoDaAvaliacao.Apurada;
        Nota = media.Valor;
        SomaPonderada = media.SomaPonderada;
        SomaDosPesos = media.SomaDosPesos;
        AreasDaReapuracao = JsonSerializer.Serialize(resultado.Areas, OpcoesDasAreas);
    }

    public static AvaliacaoDaEtapa Registrar(Guid loteId, Guid etapaProcessoId, AvaliacaoApurada apurada)
    {
        ExigirRegistravel(loteId, etapaProcessoId, apurada);
        return new AvaliacaoDaEtapa
        {
            LoteId = loteId,
            EtapaProcessoId = etapaProcessoId,
            InscricaoId = apurada.InscricaoId,
            OfertaCursoId = apurada.OfertaCursoId,
            GrupoAreaEnemCodigo = apurada.GrupoAreaEnemCodigo,
            Situacao = apurada.Situacao,
            Nota = apurada.Nota,
            SomaPonderada = apurada.Media?.SomaPonderada,
            SomaDosPesos = apurada.Media?.SomaDosPesos,
        };
    }

    public static AvaliacaoDaEtapa RegistrarPorDecisaoDeRecurso(
        Guid decisaoId, string edicaoCodigo, Guid inscricaoId, Guid etapaProcessoId,
        Guid ofertaCursoId, string grupoAreaEnemCodigo, ResultadoDaReapuracaoDoEnem resultado)
    {
        ExigirReapuracao(decisaoId, edicaoCodigo, inscricaoId, etapaProcessoId, ofertaCursoId, grupoAreaEnemCodigo, resultado);
        return new AvaliacaoDaEtapa(decisaoId, edicaoCodigo, inscricaoId, etapaProcessoId, ofertaCursoId, grupoAreaEnemCodigo, resultado);
    }

    public static AreaDaAvaliacao[] LerAreasDaReapuracao(string documento) =>
        JsonSerializer.Deserialize<AreaDaAvaliacao[]>(documento, OpcoesDasAreas)!;

    private static void ExigirReapuracao(Guid decisaoId, string edicaoCodigo, Guid inscricaoId, Guid etapaProcessoId,
        Guid ofertaCursoId, string grupoAreaEnemCodigo, ResultadoDaReapuracaoDoEnem resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);
        ArgumentOutOfRangeException.ThrowIfEqual(decisaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(inscricaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(ofertaCursoId, Guid.Empty);
        ArgumentException.ThrowIfNullOrWhiteSpace(grupoAreaEnemCodigo);
        _ = EdicaoDoEnemDaNota.De(edicaoCodigo);
        if (resultado.Situacao != SituacaoDaReapuracaoDoEnem.Apurada || resultado.Media is null)
            throw new ArgumentException("A reapuração deve ter nota apurada.", nameof(resultado));
        AvaliacaoApurada apurada = new(inscricaoId, ofertaCursoId, grupoAreaEnemCodigo, SituacaoDaAvaliacao.Apurada, resultado.Media);
        if (apurada.Violacao() is { } violacao) throw new ArgumentException(violacao, nameof(resultado));
    }

    private static void ExigirRegistravel(Guid loteId, Guid etapaProcessoId, AvaliacaoApurada apurada)
    {
        ArgumentNullException.ThrowIfNull(apurada);
        ArgumentOutOfRangeException.ThrowIfEqual(loteId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(etapaProcessoId, Guid.Empty);
        if (apurada.Violacao() is { } violacao)
        {
            throw new ArgumentException(violacao, nameof(apurada));
        }
    }
}
