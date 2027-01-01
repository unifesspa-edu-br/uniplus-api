namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O que sustenta um resultado no preliminar da chamada: parecer, falta à sessão ou falta de envio. Não se altera nem se exclui:
/// o ciclo seguinte é outra publicação, com registros próprios.
/// </summary>
/// <remarks>Não guarda a decisão: ela vem do parecer cifrado ou é desfavorável pela falta.</remarks>
public sealed class ResultadoDaAvaliacao : IForensicEntity
{
    public Guid Id { get; private init; }

    /// <summary>A publicação original do preliminar.</summary>
    public Guid AtoId { get; private init; }

    public OrigemDoResultadoDaAvaliacao Origem { get; private init; }

    /// <summary>A avaliação que a banca concluiu; vazia quando a pessoa não concluiu o envio, porque então não há o que avaliar.</summary>
    public Guid? AvaliacaoId { get; private init; }

    /// <summary>O parecer que valia na publicação; presente só quando a origem é o parecer.</summary>
    public Guid? ParecerId { get; private init; }

    /// <summary>O registro de falta que valia na publicação.</summary>
    public Guid? PresencaId { get; private init; }

    /// <summary>A convocação de quem não concluiu o envio; com parecer, a convocação se lê no encaminhamento à banca.</summary>
    public Guid? ConvocacaoId { get; private init; }

    /// <summary>A inscrição de quem não concluiu o envio; com parecer, a inscrição se lê no encaminhamento à banca.</summary>
    public Guid? InscricaoId { get; private init; }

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

    /// <summary>O resultado da avaliação encerrada pela falta à sessão.</summary>
    public static ResultadoDaAvaliacao DaFaltaVigente(Guid atoId, Guid avaliacaoId, Guid presencaId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(atoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(avaliacaoId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(presencaId, Guid.Empty);
        return new()
        {
            Id = Guid.CreateVersion7(),
            AtoId = atoId,
            AvaliacaoId = avaliacaoId,
            Origem = OrigemDoResultadoDaAvaliacao.Falta,
            PresencaId = presencaId,
        };
    }

    /// <summary>O resultado de quem não concluiu o envio dos documentos no prazo.</summary>
    /// <remarks>Quem chama confere antes que o prazo terminou e que a pessoa não concluiu o envio desta convocação.</remarks>
    public static ResultadoDaAvaliacao DeQuemNaoEnviou(Guid atoId, ConvocacaoDaChamada convocacao)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(atoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(convocacao);
        if (convocacao.Id == Guid.Empty || convocacao.InscricaoId == Guid.Empty)
            throw new ArgumentException("A convocação e a inscrição devem ser informadas.", nameof(convocacao));

        return new()
        {
            Id = Guid.CreateVersion7(),
            AtoId = atoId,
            Origem = OrigemDoResultadoDaAvaliacao.SemEnvio,
            ConvocacaoId = convocacao.Id,
            InscricaoId = convocacao.InscricaoId,
        };
    }
}
