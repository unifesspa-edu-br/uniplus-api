namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposConceito;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Configuracao.Application.Commands.CalendariosDiasUteis;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public static class AtualizarTipoConceitoCommandHandler
{
    public static async Task<Result> Handle(
        AtualizarTipoConceitoCommand command,
        ITipoConceitoRepository repository,
        IUnitOfWork unitOfWork,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(unitOfWork);

        Result<DefinicaoValidada> definicao = DefinicaoDoComando.De(command).Validar();
        TipoConceito? tipo = await repository.ObterPorIdAsync(command.Id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> erros = DefinicaoDoComando.NoCaminhoDaDefinicao(definicao.Errors);
        if (tipo is null)
        {
            return RecusasDoCadastro.RegistroNaoEncontrado(erros, RecusasDoTipoConceito.NaoEncontrado());
        }

        return await AtualizarExistenteAsync(tipo, definicao, erros, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result> AtualizarExistenteAsync(
        TipoConceito tipo, Result<DefinicaoValidada> definicao, IReadOnlyList<FieldError> recusas,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (recusas.Count > 0)
        {
            return Result.ValidationFailure(recusas);
        }

        tipo.Atualizar(definicao.Value!);
        return await Salvar(unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    // Endpoint com [RequiresIdempotencyKey]: o conflito do xmin não propaga (ADR-0119). O descarte
    // impede que o SaveChangesAsync do outbox reencontre a substituição dos valores depois do retorno.
    private static async Task<Result> Salvar(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Success();
        }
        catch (Exception ex) when (OptimisticConcurrencyViolation.Is(ex) || ColisaoDeSubstituicaoConcorrente.Ocorreu(ex))
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return Result.Failure(RecusasDoTipoConceito.ConflitoDeConcorrencia());
        }
    }
}
