namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class ConfirmarEnvioDoAssinadoCommandHandler
{
    public static async Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarEnvioDoAssinadoCommand command, DocumentoDoItemQueRecebeAssinatura doItem, EnvioDaListaAssinada envio, IProcessoSeletivoRepository processos,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(doItem);
        ArgumentNullException.ThrowIfNull(envio);
        ArgumentNullException.ThrowIfNull(processos);
        await processos.TravarParaCalcularAClassificacaoAsync(command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<PdfParaAssinar> pdf = await doItem
            .ObterAsync(command.ProcessoSeletivoId, command.Item, command.DocumentoId, command.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (pdf.IsFailure) return Recusado(pdf.Error!);
        return await ConfirmarDoPdfAsync(command, doItem, envio, pdf.Value!, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinadoDoResultadoDto>, IEnumerable<object>)> ConfirmarDoPdfAsync(
        ConfirmarEnvioDoAssinadoCommand command, DocumentoDoItemQueRecebeAssinatura doItem, EnvioDaListaAssinada envio,
        PdfParaAssinar pdf, CancellationToken cancellationToken)
    {
        Result<DocumentoAPublicar> assinado = await envio
            .ObterAsync(pdf.Gerado, command.AssinadoId, cancellationToken).ConfigureAwait(false);
        if (assinado.IsFailure) return Recusado(assinado.Error!);
        DomainError? recusa = await doItem.RecusaDoRecebimentoAsync(command.ProcessoSeletivoId, command.Item, pdf, cancellationToken)
            .ConfigureAwait(false);
        return recusa is null
            ? await envio.ConfirmarAsync(assinado.Value!, command.ETag, cancellationToken).ConfigureAwait(false)
            : Recusado(recusa);
    }

    private static (Result<AssinadoDoResultadoDto>, IEnumerable<object>) Recusado(DomainError recusa) =>
        (Result<AssinadoDoResultadoDto>.Failure(recusa), []);
}
