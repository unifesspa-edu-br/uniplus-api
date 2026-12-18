namespace Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="CriarCalendarioDiasUteisCommand"/> (convention-based
/// Wolverine): constrói o agregado (token de abrangência analisado e invariantes
/// de coerência conferidas no próprio <c>CalendarioDiasUteis.Criar</c>), persiste
/// e commita. Sem checagem de unicidade — <c>VersaoDoCalendario</c> não é chave natural.
/// </summary>
public static class CriarCalendarioDiasUteisCommandHandler
{
    public static async Task<Result<Guid>> Handle(
        CriarCalendarioDiasUteisCommand command,
        ICalendarioDiasUteisRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<CalendarioDiasUteis> calendarioResult = CriarCalendario(command);

        if (calendarioResult.IsFailure)
        {
            return Result<Guid>.ValidationFailure(calendarioResult.Errors);
        }

        return await PersistirCalendarioAsync(calendarioResult.Value!, repository, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Guid>> PersistirCalendarioAsync(
        CalendarioDiasUteis calendario, ICalendarioDiasUteisRepository repository, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        await repository.AdicionarAsync(calendario, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
        return Result<Guid>.Success(calendario.Id);
    }

    private static Result<CalendarioDiasUteis> CriarCalendario(CriarCalendarioDiasUteisCommand command) =>
        CalendarioDiasUteis.Criar(
            command.VersaoDoCalendario,
            command.InicioDaCobertura,
            command.FimDaCobertura,
            command.DiasNaoUteis?.Select(d => d is null
                ? null
                : new DiaNaoUtilCriacao(
                    d.Abrangencia,
                    d.MunicipioIbge,
                    d.MunicipioNome,
                    d.MunicipioUf,
                    d.Data,
                    d.Descricao,
                    d.Uf)).ToList());
}
