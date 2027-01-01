namespace Unifesspa.UniPlus.Selecao.Application.Commands.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public static class ConfirmarAssinadoDaListaCommandHandler
{
    public static async Task<(Result<AssinadoDoResultadoDto> Resposta, IEnumerable<object> Mensagens)> Handle(
        ConfirmarAssinadoDaListaCommand command, AssinadoDaListaDaChamada lista, ConferenciaDoAssinadoDaChamada conferencia, EnvioDaListaAssinada envio,
        IProcessoSeletivoRepository processos, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(lista);
        ArgumentNullException.ThrowIfNull(conferencia);
        ArgumentNullException.ThrowIfNull(envio);
        ArgumentNullException.ThrowIfNull(processos);
        await processos.TravarParaCalcularAClassificacaoAsync(command.Lista.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        Result<(ChamadaLocalizada Chamada, PdfParaAssinar Pdf)> lido = await lista
            .LocalizarAsync(command.Lista, command.ArquivoId, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return Recusado(lido.Error!);
        return await ConfirmarDoPdfAsync(command, conferencia, envio, lido.Value, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<(Result<AssinadoDoResultadoDto>, IEnumerable<object>)> ConfirmarDoPdfAsync(
        ConfirmarAssinadoDaListaCommand command, ConferenciaDoAssinadoDaChamada conferencia, EnvioDaListaAssinada envio,
        (ChamadaLocalizada Chamada, PdfParaAssinar Pdf) lido, CancellationToken cancellationToken)
    {
        Result<DocumentoAPublicar> assinado = await envio
            .ObterAsync(lido.Pdf.Gerado, command.AssinadoId, cancellationToken).ConfigureAwait(false);
        if (assinado.IsFailure) return Recusado(assinado.Error!);
        DomainError? recusa = await conferencia.RecusaAsync(lido.Chamada, lido.Pdf, cancellationToken).ConfigureAwait(false);
        return recusa is null
            ? await envio.ConfirmarAsync(assinado.Value!, command.ETag, cancellationToken).ConfigureAwait(false)
            : Recusado(recusa);
    }

    private static (Result<AssinadoDoResultadoDto>, IEnumerable<object>) Recusado(DomainError recusa) =>
        (Result<AssinadoDoResultadoDto>.Failure(recusa), []);
}
