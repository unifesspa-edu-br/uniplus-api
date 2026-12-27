namespace Unifesspa.UniPlus.Selecao.Application.Commands.JulgamentosDeRecurso;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public static class EncerrarVotacaoDoJulgamentoCommandHandler
{
    public static async Task<Result<ReciboDoEncerramentoDaVotacaoDto>> Handle(
        EncerrarVotacaoDoJulgamentoCommand command, JulgamentoSobTrava sobTrava, GravacaoDoJulgamento gravacao, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(sobTrava);
        ArgumentNullException.ThrowIfNull(gravacao);
        Result<AtoNoJulgamento> obtido = await sobTrava
            .ObterAsync(command.Alvo, PermissaoSelecao.RecursosPresidirJulgamento, cancellationToken).ConfigureAwait(false);
        if (obtido.Value is not { } ato) { return Result<ReciboDoEncerramentoDaVotacaoDto>.Failure(obtido.Error!); }

        Result<VotacaoDoJulgamento> votacao = ato.Julgamento.Encerrar(ato.Atuacao, command.PropostaId);
        if (votacao.IsFailure) { return Result<ReciboDoEncerramentoDaVotacaoDto>.ValidationFailure(votacao.Errors); }

        Result gravado = await gravacao.GravarAsync(ato.Julgamento, cancellationToken).ConfigureAwait(false);
        return gravado.IsSuccess
            ? Result<ReciboDoEncerramentoDaVotacaoDto>.Success(new(votacao.Value!.Id))
            : Result<ReciboDoEncerramentoDaVotacaoDto>.Failure(gravado.Error!);
    }
}
