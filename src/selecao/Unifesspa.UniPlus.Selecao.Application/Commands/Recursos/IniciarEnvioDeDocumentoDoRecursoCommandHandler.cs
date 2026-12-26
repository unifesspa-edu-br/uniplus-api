namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Trava a linha do processo em modo compartilhado antes de qualquer leitura (UNI-REQ-0382) e grava o arquivo pendente.</summary>
public static class IniciarEnvioDeDocumentoDoRecursoCommandHandler
{
    public static async Task<Result<IniciarEnvioDeDocumentoDaInscricaoDto>> Handle(
        IniciarEnvioDeDocumentoDoRecursoCommand command, IProcessoSeletivoRepository processos, InicioDoEnvioNoRecurso inicio,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(inicio);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<IniciarEnvioDeDocumentoDaInscricaoDto> iniciado = await inicio.IniciarAsync(command, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = await GravacaoDosDocumentosDoRecurso
            .GravarAsync(iniciado.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0 ? Result<IniciarEnvioDeDocumentoDaInscricaoDto>.ValidationFailure(recusas) : iniciado;
    }
}
