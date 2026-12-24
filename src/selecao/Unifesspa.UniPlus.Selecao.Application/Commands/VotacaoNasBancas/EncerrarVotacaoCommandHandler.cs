namespace Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

public static class EncerrarVotacaoCommandHandler
{
    public static Task<Result<EncerramentoDaVotacaoDto>> Handle(
        EncerrarVotacaoCommand command, EncerramentoDaAvaliacaoEmVotacao encerramento, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(encerramento);
        return encerramento.EncerrarAsync(command, cancellationToken);
    }
}
