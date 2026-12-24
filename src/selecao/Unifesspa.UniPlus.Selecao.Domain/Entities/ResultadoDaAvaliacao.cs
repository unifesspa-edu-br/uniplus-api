namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O que sustenta o resultado de uma avaliação na publicação do preliminar da chamada: o parecer que valia naquele momento. Não se
/// altera nem se exclui: o ciclo seguinte é outra publicação, com registros próprios.
/// </summary>
/// <remarks>Não guarda se a pessoa foi deferida: isso se lê no parecer, que é cifrado.</remarks>
public sealed class ResultadoDaAvaliacao : IForensicEntity
{
    public Guid Id { get; private init; }

    /// <summary>A publicação original do preliminar.</summary>
    public Guid AtoId { get; private init; }

    public Guid AvaliacaoId { get; private init; }

    public OrigemDoResultadoDaAvaliacao Origem { get; private init; }

    /// <summary>O parecer que valia na publicação.</summary>
    public Guid ParecerId { get; private init; }

    private ResultadoDaAvaliacao() { }

    /// <summary>O resultado da avaliação que tem parecer vigente.</summary>
    /// <remarks>Quem chama lê o parecer com o processo travado; o banco confere, ao gravar, que ele ainda é o que vale.</remarks>
    public static ResultadoDaAvaliacao DoParecerVigente(Guid atoId, Guid avaliacaoId, Guid parecerId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(atoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(parecerId, Guid.Empty);

        return new()
        {
            Id = Guid.CreateVersion7(),
            AtoId = atoId,
            AvaliacaoId = avaliacaoId,
            Origem = OrigemDoResultadoDaAvaliacao.Parecer,
            ParecerId = parecerId,
        };
    }
}
