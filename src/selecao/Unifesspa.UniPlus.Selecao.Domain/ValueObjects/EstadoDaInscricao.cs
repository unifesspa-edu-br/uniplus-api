namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

public sealed record EstadoDaInscricao
{
    private EstadoDaInscricao(SituacaoInscricao situacao, string? numeroInscricao, CancelamentoDaInscricao? cancelamento)
    {
        Situacao = situacao;
        NumeroInscricao = numeroInscricao;
        Cancelamento = cancelamento;
    }

    public SituacaoInscricao Situacao { get; }
    public string? NumeroInscricao { get; }
    public CancelamentoDaInscricao? Cancelamento { get; }

    public static EstadoDaInscricao Inicial => new(SituacaoInscricao.Rascunho, null, null);

    public static EstadoDaInscricao Reidratar(SituacaoInscricao situacao, string? numeroInscricao, CancelamentoDaInscricao? cancelamento) =>
        new(situacao, numeroInscricao, cancelamento);

    /// <summary>A inscrição cancelada não muda mais nem é analisada: para se inscrever de novo, inicia-se outra.</summary>
    internal static DomainError? RecusaDaCancelada(SituacaoInscricao situacao) => situacao == SituacaoInscricao.Cancelada
        ? new DomainError(
            InscricaoErrorCodes.InscricaoCancelada,
            "Esta inscrição foi cancelada e não pode mais ser alterada. Para participar, inicie uma nova inscrição.")
        : null;

    /// <summary>A inscrição cancelada não tem comprovante para exibir nem imprimir; os já emitidos ficam preservados, sem exibição.</summary>
    public DomainError? ConferirComprovanteEmitivel() => Situacao == SituacaoInscricao.Cancelada
        ? new DomainError(InscricaoErrorCodes.ComprovanteDeInscricaoCancelada, "Esta inscrição foi cancelada e não tem comprovante para exibir nem imprimir.")
        : null;

    /// <summary>
    /// O que o candidato pode fazer com a inscrição, dado se as inscrições estão abertas. Corrigir e
    /// cancelar pedem inscrição enviada e período aberto; continuar e descartar pedem rascunho e período aberto.
    /// </summary>
    public AcoesDaInscricao AcoesPermitidas(bool inscricoesAbertas) => new(
        PodeContinuar: Situacao == SituacaoInscricao.Rascunho && inscricoesAbertas,
        PodeCorrigir: Situacao == SituacaoInscricao.Enviada && inscricoesAbertas,
        PodeCancelar: Situacao == SituacaoInscricao.Enviada && inscricoesAbertas,
        PodeDescartar: Situacao == SituacaoInscricao.Rascunho && inscricoesAbertas);

    internal EstadoDaInscricao AtribuirNumeroSeNecessario(string numeroInscricao) =>
        new(Situacao, NumeroInscricao ?? numeroInscricao, Cancelamento);

    internal EstadoDaInscricao SubmeterAposConferencia(string numeroInscricao) =>
        new(SituacaoInscricao.Enviada, NumeroInscricao ?? numeroInscricao, Cancelamento);

    internal EstadoDaInscricao CancelarAposConferencia(CancelamentoDaInscricao cancelamento) =>
        new(SituacaoInscricao.Cancelada, NumeroInscricao, cancelamento);
}
