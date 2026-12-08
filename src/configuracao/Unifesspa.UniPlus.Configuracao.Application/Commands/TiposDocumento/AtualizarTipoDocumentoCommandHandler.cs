namespace Unifesspa.UniPlus.Configuracao.Application.Commands.TiposDocumento;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Handler do <see cref="AtualizarTipoDocumentoCommand"/>: confere a declaração e o cadastro antes de gravar.
/// A unicidade do código exclui o próprio tipo (<see cref="GravacaoDoTipoDocumento"/>).
/// </summary>
public static class AtualizarTipoDocumentoCommandHandler
{
    public static Task<Result> Handle(
        AtualizarTipoDocumentoCommand command,
        GravacaoDoTipoDocumento gravacao,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(gravacao);

        return gravacao.EditarAsync(command.Id, command.Declaracao(), cancellationToken);
    }
}
