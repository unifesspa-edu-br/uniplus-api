namespace Unifesspa.UniPlus.Selecao.Application.Commands.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Trava a linha do processo em modo compartilhado antes de qualquer leitura (UNI-REQ-0382) e grava a retirada.</summary>
public static class RetirarArquivoDoRecursoCommandHandler
{
    public static async Task<Result> Handle(
        RetirarArquivoDoRecursoCommand command, IProcessoSeletivoRepository processos, RetiradaDoArquivoDoRecurso retirada,
        IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(processos);
        ArgumentNullException.ThrowIfNull(retirada);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        await processos.TravarParaLeituraAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result retirado = await retirada.RetirarAsync(command, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<FieldError> recusas = await GravacaoDosDocumentosDoRecurso
            .GravarAsync(retirado.Errors, unitOfWork, cancellationToken).ConfigureAwait(false);

        return recusas.Count > 0 ? Result.ValidationFailure(recusas) : retirado;
    }
}
