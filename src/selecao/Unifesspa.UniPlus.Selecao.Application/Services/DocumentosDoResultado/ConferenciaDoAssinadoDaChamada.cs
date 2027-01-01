namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>Confere a publicação do item e a atualidade da lista antes de receber o assinado.</summary>
public sealed class ConferenciaDoAssinadoDaChamada(
    LeituraDosCiclosDosItens ciclos, ConferenciaDoDocumentoNaPublicacao conferencia, TimeProvider relogio)
{
    /// <returns>Nulo quando o arquivo assinado pode ser recebido.</returns>
    internal async Task<DomainError?> RecusaAsync(ChamadaLocalizada chamada, PdfParaAssinar pdf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(chamada);
        ArgumentNullException.ThrowIfNull(pdf);
        Result<CiclosDosItensDoEdital> lidos = await ciclos.LerAsync(chamada.Origem.ProcessoId,
            chamada.Origem.NumeroDaVersaoVigente, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) return lidos.Error;
        if (chamada.Item.JaPublicado(lidos.Value!, chamada.Chamada.ChamadaId) is not null)
            return DocumentoDoItemQueRecebeAssinatura.JaPublicado;
        DomainError? recusa = await conferencia.RecusaAsync(pdf.Documento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return recusa?.Code == PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado ? DocumentoDoItemQueRecebeAssinatura.NaoGerado : recusa;
    }
}
