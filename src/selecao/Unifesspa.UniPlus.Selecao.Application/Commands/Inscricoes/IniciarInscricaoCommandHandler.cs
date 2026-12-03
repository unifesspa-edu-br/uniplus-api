namespace Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;

using Domain.Entities;

using DTOs;

using Kernel.Domain.ValueObjects;
using Kernel.Results;

using Services;
using Services.Inscricoes;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Persistence;

/// <summary>Inicia a inscrição do titular ou devolve a existente, inclusive após colisão no índice único.</summary>
public static class IniciarInscricaoCommandHandler
{
    public static async Task<Result<InscricaoDto>> Handle(
        IniciarInscricaoCommand command, InscricaoDoDono dono, IUserContext usuario,
        InicioDaInscricao inicio, LeituraDaInscricao leitura, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(dono);
        ArgumentNullException.ThrowIfNull(usuario);
        ArgumentNullException.ThrowIfNull(inicio);
        ArgumentNullException.ThrowIfNull(leitura);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        Result<Cpf> cpf = InscricaoDoDono.CpfDoToken(usuario, "se inscrever");
        if (cpf.IsFailure)
        {
            return Result<InscricaoDto>.Failure(cpf.Error!);
        }
        Result<Inscricao> resultado = await IniciarOuLerAsync(command.ProcessoSeletivoId, cpf.Value!, dono, inicio, unitOfWork, cancellationToken).ConfigureAwait(false);
        return await LerResultadoAsync(resultado, leitura, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Inscricao>> IniciarOuLerAsync(
        Guid processoId, Cpf cpf, InscricaoDoDono dono, InicioDaInscricao inicio,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<Inscricao> ativa = await dono.ObterAtivaDoCpfAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        if (ativa.IsSuccess || ativa.Error != Inscricao.NaoEncontrada)
        {
            return ativa;
        }
        DomainError? erro = await dono.ConferirContasDoProcessoAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        return erro is not null
            ? Result<Inscricao>.Failure(erro)
            : await IniciarEConfirmarAsync(processoId, cpf, dono, inicio, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Inscricao>> IniciarEConfirmarAsync(
        Guid processoId, Cpf cpf, InscricaoDoDono dono, InicioDaInscricao inicio,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        Result<Inscricao> criada = await inicio.IniciarAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        if (criada.IsFailure)
        {
            return criada;
        }
        return await ConfirmarAsync(criada, processoId, cpf, dono, unitOfWork, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<Result<Inscricao>> ConfirmarAsync(
        Result<Inscricao> criada, Guid processoId, Cpf cpf, InscricaoDoDono dono,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);
            return criada;
        }
        catch (Exception ex) when (ConstraintVioladaNaGravacao.NomeDaConstraintViolada(ex) == InscricaoConstraintViolation.ProcessoCpfConstraint)
        {
            unitOfWork.DescartarAlteracoesNaoSalvas();
            return await RelerVencedoraAsync(processoId, cpf, dono, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Result<Inscricao>> RelerVencedoraAsync(
        Guid processoId, Cpf cpf, InscricaoDoDono dono, CancellationToken cancellationToken)
    {
        Result<Inscricao> vencedora = await dono.ObterAtivaDoCpfAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        return vencedora.Error == Inscricao.NaoEncontrada
            ? Result<Inscricao>.Failure(new DomainError("Inscricao.CorridaInconsistente", "A inscrição colidiu no índice único, mas não foi possível relê-la."))
            : vencedora;
    }

    private static async Task<Result<InscricaoDto>> LerResultadoAsync(
        Result<Inscricao> resultado, LeituraDaInscricao leitura, CancellationToken cancellationToken)
    {
        if (resultado.IsFailure)
        {
            return Result<InscricaoDto>.ValidationFailure(resultado.Errors);
        }
        return await leitura.LerAsync(resultado.Value!, cancellationToken).ConfigureAwait(false);
    }
}
