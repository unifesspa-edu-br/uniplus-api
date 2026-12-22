namespace Unifesspa.UniPlus.Ingresso.Application.Commands.Chamadas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Ingresso.Application.DTOs;
using Unifesspa.UniPlus.Ingresso.Domain.Entities;
using Unifesspa.UniPlus.Ingresso.Domain.Errors;
using Unifesspa.UniPlus.Ingresso.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Adia o fim do envio da chamada da fase e registra quem adiou. O processo já vem travado.</summary>
public sealed class AdiamentoDoEnvio(
    IFaseNaVersaoVigente fases,
    IChamadaRepository chamadas,
    IUserContext usuario,
    IUnitOfWork unitOfWork,
    TimeProvider relogio)
{
    public async Task<Result<ChamadaProrrogadaDto>> AdiarAsync(ProrrogarChamadaCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<FaseNaVersaoVigente> fase = await fases
            .LerAsync(command.ProcessoSeletivoId, command.FaseId, relogio.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);

        return fase.IsFailure
            ? Result<ChamadaProrrogadaDto>.Failure(fase.Error!)
            : await AdiarNaFaseAsync(command, fase.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ChamadaProrrogadaDto>> AdiarNaFaseAsync(
        ProrrogarChamadaCommand command, FaseNaVersaoVigente fase, CancellationToken cancellationToken)
    {
        Chamada? chamada = await chamadas
            .ObterDaFaseAsync(command.ChamadaId, command.ProcessoSeletivoId, fase.Chave, cancellationToken)
            .ConfigureAwait(false);

        return chamada is null
            ? Result<ChamadaProrrogadaDto>.Failure(new DomainError(
                ChamadaErrorCodes.NaoEncontrada, "Confira a chamada desta fase."))
            : await GravarAsync(chamada, command, cancellationToken).ConfigureAwait(false);
    }

    // O relógio se lê depois da trava do processo: quem esperou por ela não adia um envio que terminou nesse intervalo.
    private async Task<Result<ChamadaProrrogadaDto>> GravarAsync(
        Chamada chamada, ProrrogarChamadaCommand command, CancellationToken cancellationToken)
    {
        Result<ProrrogacaoDaChamada> prorrogacao = chamada.Prorrogar(
            command.FimDoEnvio, command.Motivo, usuario.UserId!, usuario.NomeCompleto, relogio.GetUtcNow());
        if (prorrogacao.IsFailure)
        {
            return Result<ChamadaProrrogadaDto>.ValidationFailure(prorrogacao.Errors);
        }

        await chamadas.AdicionarProrrogacaoAsync(prorrogacao.Value!, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SalvarAlteracoesAsync(cancellationToken).ConfigureAwait(false);

        return Result<ChamadaProrrogadaDto>.Success(ChamadaProrrogadaDto.De(chamada, prorrogacao.Value!));
    }
}
