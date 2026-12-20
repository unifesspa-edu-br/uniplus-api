namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;

public sealed class AvaliacaoDoConflito : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid LinhaDoConflitoId { get; private init; }
    public Guid OcorrenciaId { get; private init; }
    public Guid OfertaCursoId { get; private init; }
    public string GrupoAreaEnemCodigo { get; private init; } = null!;
    public decimal SomaPonderada { get; private init; }
    public decimal SomaDosPesos { get; private init; }

    private AvaliacaoDoConflito() { }

    public static AvaliacaoDoConflito Criar(Guid linhaDoConflitoId, Guid ocorrenciaId, AvaliacaoDaLinhaEmConflito avaliacao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(linhaDoConflitoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(ocorrenciaId, Guid.Empty);
        ConferirAvaliacao(avaliacao);
        return new AvaliacaoDoConflito
        {
            LinhaDoConflitoId = linhaDoConflitoId,
            OcorrenciaId = ocorrenciaId,
            OfertaCursoId = avaliacao.OfertaCursoId,
            GrupoAreaEnemCodigo = avaliacao.GrupoAreaEnemCodigo,
            SomaPonderada = avaliacao.Media.SomaPonderada,
            SomaDosPesos = avaliacao.Media.SomaDosPesos,
        };
    }

    private static void ConferirAvaliacao(AvaliacaoDaLinhaEmConflito avaliacao)
    {
        ArgumentNullException.ThrowIfNull(avaliacao);
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacao.OfertaCursoId, Guid.Empty, nameof(avaliacao));
        ArgumentException.ThrowIfNullOrWhiteSpace(avaliacao.GrupoAreaEnemCodigo, nameof(avaliacao));
        ArgumentNullException.ThrowIfNull(avaliacao.Media, nameof(avaliacao));
    }
}
