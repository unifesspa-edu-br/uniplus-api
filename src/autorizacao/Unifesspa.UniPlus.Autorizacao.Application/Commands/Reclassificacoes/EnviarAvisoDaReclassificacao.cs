namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Reclassificacoes;

using Unifesspa.UniPlus.Application.Abstractions.Email;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Messaging;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Enums;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>Avisa um dado da reclassificação: grava a linha de aviso e deixa o e-mail no outbox da mesma transação.</summary>
public sealed record EnviarAvisoDaReclassificacaoCommand(OrigemDoAviso Origem, Guid DadoId) : ICommand<Result<bool>>;

/// <summary>
/// O aviso de um dado, numa transação: a linha de <c>avisos_da_reclassificacao</c> e os e-mails entram juntos ou nenhum
/// entra. A unicidade da linha por origem e dado barra o segundo aviso; a execução concorrente que perde a corrida falha
/// e a rotina a tenta de novo no ciclo seguinte.
/// </summary>
public static class EnviarAvisoDaReclassificacaoCommandHandler
{
    public static async Task<(Result<bool> Resposta, IEnumerable<object> Mensagens)> Handle(
        EnviarAvisoDaReclassificacaoCommand command,
        AvisosDaReclassificacao avisos,
        IReclassificacaoRepository reclassificacoes,
        IUnitOfWork unitOfWork,
        TimeProvider clock,
        IRegistroDePedidosDeEmail registro,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registro);
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(avisos);
        ArgumentNullException.ThrowIfNull(reclassificacoes);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(clock);

        IReadOnlyList<EnviarEmail>? emails = await avisos
            .MontarAsync(new DadoSemAviso(command.Origem, command.DadoId), cancellationToken)
            .ConfigureAwait(false);
        (Result<bool> resposta, IEnumerable<object> mensagens) = emails is null
            ? (Result<bool>.Success(false), [])
            : await GravarOAvisoAsync(command, emails, reclassificacoes, unitOfWork, clock, cancellationToken).ConfigureAwait(false);
        return (resposta, await registro.ConverterAsync(mensagens, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>O dado passa a ter aviso: a linha de <c>avisos_da_reclassificacao</c> e os e-mails entram na mesma gravação.</summary>
    private static async Task<(Result<bool> Resposta, IEnumerable<object> Mensagens)> GravarOAvisoAsync(
        EnviarAvisoDaReclassificacaoCommand command,
        IReadOnlyList<EnviarEmail> emails,
        IReclassificacaoRepository reclassificacoes,
        IUnitOfWork unitOfWork,
        TimeProvider clock,
        CancellationToken cancellationToken)
    {
        reclassificacoes.Adicionar(AvisoDaReclassificacao.Registrar(command.Origem, command.DadoId, clock.GetUtcNow()));
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return (Result<bool>.Success(true), emails);
    }
}
