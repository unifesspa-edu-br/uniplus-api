namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A inscrição de que o token é dono, pelo id: a de outro CPF responde como inexistente, porque o id não confirma a existência da
/// inscrição de ninguém, e o mesmo CPF com outro <c>contaId</c> é identidade trocada (<see cref="TitularDaInscricao.ConferirDono"/>).
/// </summary>
public sealed class InscricaoDoDono(IConsultasDaInscricaoDoDono inscricaoRepository, IUserContext userContext)
{
    public async Task<Result<Inscricao>> ObterAsync(Guid inscricaoId, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext, "acessar as próprias inscrições");
        if (cpf.IsFailure)
        {
            return Result<Inscricao>.Failure(cpf.Error!);
        }

        return await ObterDoCpfAsync(inscricaoId, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Inscricao>> ObterDoCpfAsync(Guid inscricaoId, Cpf cpf, CancellationToken cancellationToken)
    {
        string? conta = await inscricaoRepository.ObterContaPorIdECpfAsync(inscricaoId, cpf, cancellationToken).ConfigureAwait(false);
        DonoDaInscricao? dono = conta is null ? null : new DonoDaInscricao(inscricaoId, conta);
        return await LerDoDonoAsync(dono, cpf, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<Inscricao>> LerDoDonoAsync(DonoDaInscricao? dono, Cpf cpf, CancellationToken cancellationToken)
    {
        Result<DonoDaInscricao> conferido = Conferir(dono, cpf);
        if (conferido.IsFailure)
        {
            return Result<Inscricao>.Failure(conferido.Error!);
        }

        Inscricao? inscricao = await inscricaoRepository.ObterPorIdECpfEContaAsync(
            conferido.Value!.InscricaoId, cpf, conferido.Value!.ContaId, cancellationToken).ConfigureAwait(false);
        return DoDono(inscricao, userContext);
    }

    // A ausente responde como inexistente; o mesmo CPF com outra conta é identidade trocada.
    private Result<DonoDaInscricao> Conferir(DonoDaInscricao? dono, Cpf cpf)
    {
        if (dono is null)
        {
            return Result<DonoDaInscricao>.Failure(Inscricao.NaoEncontrada);
        }

        DomainError? erro = TitularDaInscricao.Reidratar(cpf, dono.ContaId, string.Empty).ConferirDono(userContext.UserId);
        return erro is null ? Result<DonoDaInscricao>.Success(dono) : Result<DonoDaInscricao>.Failure(erro);
    }

    /// <summary>A inscrição ativa do candidato no processo, com a identidade da conta conferida.</summary>
    public async Task<Result<Inscricao>> ObterAtivaAsync(Guid processoSeletivoId, string acao, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext, acao);
        if (cpf.IsFailure)
        {
            return Result<Inscricao>.Failure(cpf.Error!);
        }

        return await ObterAtivaDoCpfAsync(processoSeletivoId, cpf.Value!, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// O identificador da inscrição ativa do candidato no processo, com a identidade da conta conferida, sem ler nem decifrar os dados dela.
    /// </summary>
    public async Task<Result<Guid>> ObterIdDaAtivaAsync(Guid processoSeletivoId, string acao, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext, acao);
        if (cpf.IsFailure)
        {
            return Result<Guid>.Failure(cpf.Error!);
        }

        DonoDaInscricao? dono = await inscricaoRepository
            .ObterDonoDaAtivaPorProcessoECpfAsync(processoSeletivoId, cpf.Value!, cancellationToken).ConfigureAwait(false);
        Result<DonoDaInscricao> conferido = Conferir(dono, cpf.Value!);
        return conferido.IsSuccess ? Result<Guid>.Success(conferido.Value!.InscricaoId) : Result<Guid>.Failure(conferido.Error!);
    }

    /// <summary>
    /// A mesma inscrição de <see cref="ObterAtivaAsync"/>, travada até o fim da transação. É lida depois da trava, para já trazer o que o
    /// pedido anterior gravou.
    /// </summary>
    internal async Task<Result<Inscricao>> ObterAtivaTravadaAsync(
        Guid processoSeletivoId, string acao, ITravaDaInscricao trava, CancellationToken cancellationToken)
    {
        Result<Cpf> cpf = CpfDoToken(userContext, acao);
        if (cpf.IsFailure)
        {
            return Result<Inscricao>.Failure(cpf.Error!);
        }

        Guid? travada = await TravarAtivaDoCpfAsync(processoSeletivoId, cpf.Value!, trava, cancellationToken).ConfigureAwait(false);
        Result<Inscricao> ativa = await ObterAtivaDoCpfAsync(processoSeletivoId, cpf.Value!, cancellationToken).ConfigureAwait(false);

        // A travada pode ter sido cancelada, e outra enviada, antes da releitura: essa outra não está travada.
        return ativa.IsSuccess && ativa.Value!.Id != travada
            ? Result<Inscricao>.Failure(Inscricao.NaoEncontrada)
            : ativa;
    }

    /// <summary>Trava a inscrição ativa que o CPF tiver no processo e devolve o id dela, ou nulo quando não há nenhuma.</summary>
    private async Task<Guid?> TravarAtivaDoCpfAsync(Guid processoId, Cpf cpf, ITravaDaInscricao trava, CancellationToken cancellationToken)
    {
        DonoDaInscricao? dono = await inscricaoRepository
            .ObterDonoDaAtivaPorProcessoECpfAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        if (dono is not null)
        {
            await trava.TravarAsync(dono.InscricaoId, cancellationToken).ConfigureAwait(false);
        }

        return dono?.InscricaoId;
    }

    public async Task<Result<Inscricao>> ObterAtivaDoCpfAsync(Guid processoId, Cpf cpf, CancellationToken cancellationToken)
    {
        DonoDaInscricao? dono = await inscricaoRepository
            .ObterDonoDaAtivaPorProcessoECpfAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        return await LerDoDonoAsync(dono, cpf, cancellationToken).ConfigureAwait(false);
    }

    public async Task<DomainError?> ConferirContasDoProcessoAsync(Guid processoId, Cpf cpf, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> contas = await inscricaoRepository
            .ObterContasPorProcessoECpfAsync(processoId, cpf, cancellationToken).ConfigureAwait(false);
        return contas.Select(conta => TitularDaInscricao.Reidratar(cpf, conta, string.Empty).ConferirDono(userContext.UserId))
            .FirstOrDefault(static erro => erro is not null);
    }

    public async Task<Result<Inscricao>> ObterUltimaAsync(Guid processoSeletivoId, Cpf cpf, CancellationToken cancellationToken)
    {
        DonoDaInscricao? dono = await inscricaoRepository
            .ObterDonoDaUltimaPorProcessoECpfAsync(processoSeletivoId, cpf, cancellationToken).ConfigureAwait(false);
        return await LerDoDonoAsync(dono, cpf, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>A inscrição como do dono do token: ausente responde como inexistente e a de outra conta é identidade trocada.</summary>
    internal static Result<Inscricao> DoDono(Inscricao? inscricao, IUserContext userContext) =>
        inscricao is null
            ? Result<Inscricao>.Failure(Inscricao.NaoEncontrada)
            : inscricao.Titular.ConferirDono(userContext.UserId ?? string.Empty) is { } erroDono
                ? Result<Inscricao>.Failure(erroDono)
                : Result<Inscricao>.Success(inscricao);

    /// <summary>
    /// O CPF do token, ou a recusa de quem chega sem o claim ou com um que não é CPF; <paramref name="acao"/> diz o que o
    /// candidato tentava fazer, para a mensagem orientar.
    /// </summary>
    internal static Result<Cpf> CpfDoToken(IUserContext userContext, string acao)
    {
        if (userContext.Cpf is not { } cpfDoToken)
        {
            return Result<Cpf>.Failure(new DomainError(
                "Inscricao.CpfAusenteNoToken", $"O token não traz o claim cpf — só um candidato autenticado com CPF pode {acao}."));
        }

        Result<Cpf> cpf = Cpf.Criar(cpfDoToken);

        return cpf.IsFailure
            ? Result<Cpf>.Failure(new DomainError("Inscricao.CpfAusenteNoToken", "O claim cpf do token não é um CPF válido."))
            : cpf;
    }
}
