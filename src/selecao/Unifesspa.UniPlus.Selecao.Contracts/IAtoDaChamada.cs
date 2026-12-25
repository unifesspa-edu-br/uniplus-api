namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O ato de convocação que publica uma chamada, registrado na transação de quem grava a chamada (ADR-0170). Quem chama
/// trava antes o processo com <see cref="IFaseNaVersaoVigente.TravarProcessoComExclusividadeAsync"/>, que mantém até o
/// registro o que a conferência leu.
/// </summary>
public interface IAtoDaChamada
{
    /// <summary>
    /// Todas as recusas do ato, sem gravar: a forma dos dados, o estado do processo, o item do edital que ele
    /// cumpre e os documentos. A falha do resultado é do servidor, e não recusa do pedido: quem chama interrompe nela, sem
    /// juntá-la a outras causas.
    /// </summary>
    Task<Result<IReadOnlyList<FieldError>>> ConferirAsync(PedidoDoAtoDaChamada pedido, CancellationToken cancellationToken = default);

    /// <summary>
    /// Confere outra vez e registra o ato ligado à chamada, com a entrada dele na divulgação, sem gravar. Devolve as mensagens
    /// que quem grava tem de enviar na mesma transação. Na recusa, quem chama descarta o que ainda não gravou.
    /// </summary>
    Task<Result<IReadOnlyList<object>>> RegistrarAsync(
        PedidoDoAtoDaChamada pedido, Guid chamadaId, Guid versaoConfiguracaoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// A recusa que corresponde ao conflito que a gravação encontrou no ato, ou <see langword="null"/> quando o conflito não é
    /// dele, e quem chama deve propagar a exceção.
    /// </summary>
    DomainError? TraduzirConflitoDaGravacao(Exception excecao);
}
