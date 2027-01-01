namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Separa o PDF assinado de um documento do resultado para ser aberto. Não autoriza.</summary>
public sealed class AberturaDoAssinadoDoResultado(DocumentoDoItemQueRecebeAssinatura doItem, IDocumentoAPublicarRepository gravados,
    DisponibilidadeDosArquivosDoResultado disponibilidade)
{
    private static readonly DomainError NaoGerado = new(
        PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado, "O documento do resultado não está pronto, e não há arquivo para abrir.");
    private static readonly DomainError NaoConfirmado = new(
        DocumentoAPublicarErrorCodes.NaoConfirmado, MensagensDoDocumentoAPublicar.NaoConfirmado);

    /// <returns>O arquivo do documento e o envio assinado dele, ou a recusa quando o documento não está pronto ou o envio não foi confirmado.</returns>
    public async Task<Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Assinado)>> ObterAsync(
        ObterAcessoAoAssinadoDoResultadoQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<PdfParaAssinar> pdf = await doItem
            .ObterAsync(query.ProcessoSeletivoId, query.Item, query.DocumentoId, query.ArquivoId, cancellationToken).ConfigureAwait(false);
        return pdf.IsFailure
            ? Recusado(pdf.Error!)
            : await ObterAsync(pdf.Value!, query.AssinadoId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O envio assinado de um PDF já escolhido, seja da classificação ou da lista da chamada.</summary>
    internal async Task<Result<(ArquivoDoResultado Arquivo, DocumentoAPublicar Assinado)>> ObterAsync(
        PdfParaAssinar pdf, Guid assinadoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pdf);
        DocumentoAPublicar? assinado = await gravados.ObterPorIdAsync(assinadoId, cancellationToken).ConfigureAwait(false);
        if (assinado is null || !assinado.EhAssinadoDe(pdf.Gerado)) return Recusado(AcessoAoProcesso.NaoEncontrado());
        if (pdf.Documento.Situacao != SituacaoDoDocumentoDoResultado.Pronto) return Recusado(NaoGerado);
        DomainError? recusa = await disponibilidade.RecusaAsync(pdf.Documento, pdf.Arquivo, assinado.Id, cancellationToken).ConfigureAwait(false);
        if (recusa is not null) return Recusado(recusa);
        return assinado.Situacao == StatusArquivoEnviado.Confirmado
            ? Result<(ArquivoDoResultado, DocumentoAPublicar)>.Success((pdf.Arquivo, assinado))
            : Recusado(NaoConfirmado);
    }

    private static Result<(ArquivoDoResultado, DocumentoAPublicar)> Recusado(DomainError recusa) =>
        Result<(ArquivoDoResultado, DocumentoAPublicar)>.Failure(recusa);
}
