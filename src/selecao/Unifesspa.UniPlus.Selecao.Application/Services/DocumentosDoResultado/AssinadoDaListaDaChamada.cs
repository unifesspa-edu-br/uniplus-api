namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Localiza o PDF da lista da chamada que recebe assinatura.</summary>
public sealed class AssinadoDaListaDaChamada(ConsultaDaListaDaChamada consulta, DocumentoDoItemQueRecebeAssinatura pdfs)
{
    /// <returns>A chamada e o PDF, ou a mesma recusa do que não existe para documento de outra chamada, arquivo que não é dele ou planilha.</returns>
    internal async Task<Result<(ChamadaLocalizada Chamada, PdfParaAssinar Pdf)>> LocalizarAsync(
        ObterListaDaChamadaQuery lista, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lista);
        Result<ChamadaLocalizada> chamada = await consulta.LocalizarAsync(lista, cancellationToken).ConfigureAwait(false);
        if (chamada.IsFailure) return Result<(ChamadaLocalizada, PdfParaAssinar)>.Failure(chamada.Error!);
        Result<PdfParaAssinar> pdf = await ObterDaChamadaAsync(chamada.Value!, lista, arquivoId, cancellationToken).ConfigureAwait(false);
        return pdf.IsFailure
            ? Result<(ChamadaLocalizada, PdfParaAssinar)>.Failure(pdf.Error!)
            : Result<(ChamadaLocalizada, PdfParaAssinar)>.Success((chamada.Value!, pdf.Value!));
    }

    /// <summary>O PDF de uma chamada já localizada, para quem precisa decidir o acesso antes de ler o documento.</summary>
    internal async Task<Result<PdfParaAssinar>> ObterDaChamadaAsync(
        ChamadaLocalizada chamada, ObterListaDaChamadaQuery lista, Guid arquivoId, CancellationToken cancellationToken)
    {
        Result<DocumentoDoResultado> documento = await consulta.ObterDocumentoAsync(chamada, lista, cancellationToken).ConfigureAwait(false);
        return documento.IsFailure
            ? Result<PdfParaAssinar>.Failure(documento.Error!)
            : await pdfs.ObterPdfAsync(documento.Value!, arquivoId, cancellationToken).ConfigureAwait(false);
    }
}
