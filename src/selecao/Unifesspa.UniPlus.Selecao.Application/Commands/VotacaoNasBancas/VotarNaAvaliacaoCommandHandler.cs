namespace Unifesspa.UniPlus.Selecao.Application.Commands.VotacaoNasBancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;

public static class VotarNaAvaliacaoCommandHandler
{
    public static Task<Result<VotoDaVotacaoRegistradoDto>> Handle(
        VotarNaAvaliacaoCommand command, RegistroDoVoto registro, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(registro);
        return registro.RegistrarAsync(command, cancellationToken);
    }
}
