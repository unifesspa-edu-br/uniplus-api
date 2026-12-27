namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class IniciarEnvioDoAssinadoCommandHandler
{
    public static async Task<Result<IniciarEnvioDoAssinadoDto>> Handle(
        IniciarEnvioDoAssinadoCommand command, DocumentoDoItemQueRecebeAssinatura doItem, EnvioDaListaAssinada envio, IProcessoSeletivoRepository processos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(doItem);
        ArgumentNullException.ThrowIfNull(envio);
        ArgumentNullException.ThrowIfNull(processos);
        await processos.TravarParaCalcularAClassificacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<PdfParaAssinar> pdf = await doItem
            .ObterAsync(command.ProcessoSeletivoId, command.Item, command.DocumentoId, command.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (pdf.IsFailure) return Result<IniciarEnvioDoAssinadoDto>.Failure(pdf.Error!);
        DomainError? recusa = await doItem.RecusaDoRecebimentoAsync(command.ProcessoSeletivoId, command.Item, pdf.Value!, cancellationToken)
            .ConfigureAwait(false);
        return recusa is null
            ? await envio.IniciarAsync(pdf.Value!.Gerado, cancellationToken).ConfigureAwait(false)
            : Result<IniciarEnvioDoAssinadoDto>.Failure(recusa);
    }
}
