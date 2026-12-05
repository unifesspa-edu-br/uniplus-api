namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="RemoverCalendarioDiasUteisCommand"/>. Soft-delete via
/// <c>SoftDeleteInterceptor</c>; os dias não úteis (filhos, sem soft-delete
/// próprio) permanecem intactos sob a linha soft-deleted (ADR do padrão
/// Unidade/Historico). Recusa remover o calendário vigente — trocar de vigente é
/// operação explícita (<c>MarcarVigenteCalendarioDiasUteisCommand</c>), nunca
/// efeito colateral de uma remoção. O processo seletivo guarda os dias por valor;
/// a origem serve apenas para rastrear o calendário utilizado.
/// </summary>
public static class RemoverCalendarioDiasUteisCommandHandler
{
    public static async Task<Result> Handle(
        RemoverCalendarioDiasUteisCommand command,
        ICalendarioDiasUteisRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        CalendarioDiasUteis? calendario = await repository
            .ObterPorIdAsync(command.Id, cancellationToken)
            .ConfigureAwait(false);
        if (calendario is null)
        {
            return Result.Failure(new DomainError(
                CalendarioDiasUteisErrorCodes.NaoEncontrado,
                "Calendário de dias úteis não encontrado."));
        }

        if (calendario.Vigente)
        {
            return Result.Failure(new DomainError(
                CalendarioDiasUteisErrorCodes.NaoRemoveVigente,
                "O calendário vigente não pode ser removido — marque outro calendário como vigente antes."));
        }

        repository.Remover(calendario);

        // Corrida com uma ativação concorrente do MESMO calendário (xmin, ver
        // CalendarioDiasUteisConfiguration): a checagem acima leu Vigente=false, mas
        // MarcarVigenteCalendarioDiasUteisCommandHandler pode ter marcado este
        // calendário como o vigente entre a leitura e este commit — sem o token de
        // concorrência, o resultado seria remover silenciosamente o calendário que
        // acabou de virar vigente, deixando nenhum vigente visível.
        // DbUpdateConcurrencyException propaga sem catch local: o
        // GlobalExceptionMiddleware mapeia para 409 (ADR-0119) — deixar propagar
        // evita que o SaveChangesAsync automático do outbox (ADR-0004) tente rodar
        // de novo sobre entidades ainda sujas.
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
