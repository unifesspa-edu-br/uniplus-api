namespace Unifesspa.UniPlus.Selecao.Application.Commands.CalculosDaClassificacao;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;

public static class ReenviarDecisaoSobreNotaCommandHandler
{
    public static Task<Result<ReenvioDaDecisaoSobreNotaDto>> Handle(ReenviarDecisaoSobreNotaCommand command,
        ReenvioDaDecisaoSobreNotaDoProcesso reenvio, IUserContext usuario, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(reenvio);
        return reenvio.ReenviarAsync(command, usuario, cancellationToken);
    }
}
