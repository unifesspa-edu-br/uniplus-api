namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>O PDF de um documento do resultado que vai receber a assinatura.</summary>
/// <param name="Documento">O documento, carregado pelo item com que o acesso foi decidido.</param>
/// <param name="Arquivo">O arquivo na lista do documento, com as inscrições que ele mostra.</param>
/// <param name="Gerado">O registro do PDF gerado pelo sistema.</param>
public sealed record PdfParaAssinar(DocumentoDoResultado Documento, ArquivoDoResultado Arquivo, DocumentoAPublicar Gerado);

/// <summary>
/// A parte do recebimento do assinado que é do item da classificação: acha o documento pelo item com que a permissão foi decidida e
/// diz o que impede receber o arquivo agora. Não autoriza.
/// </summary>
public sealed class DocumentoDoItemQueRecebeAssinatura(ConsultaDoDocumentoDoResultado consulta, IDocumentoAPublicarRepository gravados,
    ConfiguracaoVigenteDoProcesso configuracoes, LeituraDoResultadoPublicado resultadoPublicado, TimeProvider relogio,
    ConferenciaDoDocumentoNaPublicacao conferencia)
{
    internal static readonly DomainError JaPublicado = new(PublicacaoDoResultadoErrorCodes.ResultadoJaPublicado,
        "O resultado deste item já foi publicado neste ciclo e não recebe outro arquivo assinado.");

    internal static readonly DomainError NaoGerado = new(
        PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado, "O documento do resultado não está pronto e não recebe arquivo assinado.");

    /// <returns>O PDF, ou a mesma recusa do que não existe para documento de outro item, arquivo que não é dele ou planilha.</returns>
    public async Task<Result<PdfParaAssinar>> ObterAsync(
        Guid processoId, ItemDaClassificacao item, Guid documentoId, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        Result<DocumentoDoResultado> documento = await consulta.DoItemAsync(processoId, item, documentoId, cancellationToken).ConfigureAwait(false);
        return documento.IsFailure
            ? Result<PdfParaAssinar>.Failure(documento.Error!)
            : await ObterPdfAsync(documento.Value!, arquivoId, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>O PDF gerado de um documento que recebe assinatura, seja da classificação ou da lista da chamada.</summary>
    /// <returns>O PDF, ou a mesma recusa do que não existe para arquivo que não é do documento ou planilha.</returns>
    internal async Task<Result<PdfParaAssinar>> ObterPdfAsync(
        DocumentoDoResultado documento, Guid arquivoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        if (documento.PdfQueRecebeAssinatura(arquivoId) is not { } arquivo)
            return Result<PdfParaAssinar>.Failure(AcessoAoProcesso.NaoEncontrado());
        DocumentoAPublicar gerado = (await gravados
            .ListarDoProcessoAsync(documento.ProcessoSeletivoId, [arquivo.DocumentoAPublicarId], cancellationToken).ConfigureAwait(false)).Single();
        return Result<PdfParaAssinar>.Success(new PdfParaAssinar(documento, arquivo, gerado));
    }

    /// <summary>Primeiro a publicação do item no ciclo, depois a situação do documento.</summary>
    /// <returns>Nulo quando o arquivo assinado pode ser recebido.</returns>
    public async Task<DomainError?> RecusaDoRecebimentoAsync(
        Guid processoId, ItemDaClassificacao item, PdfParaAssinar pdf, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(pdf);
        DomainError? recusa = await RecusaPorJaPublicadoAsync(processoId, item, cancellationToken).ConfigureAwait(false)
            ?? await conferencia.RecusaAsync(pdf.Documento, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        return recusa?.Code == PublicacaoDoResultadoErrorCodes.DocumentoNaoGerado ? NaoGerado : recusa;
    }

    private async Task<DomainError?> RecusaPorJaPublicadoAsync(Guid processoId, ItemDaClassificacao item, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await configuracoes
            .LerDaVersaoAsync(processoId, item.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (vigente.IsFailure) return vigente.Error;
        if (ProjecaoDosProdutosPrevistos.ProdutoDeclarado(vigente.Value!.Configuracao, item.ProdutoId) is not { } declarado)
            return AcessoAoProcesso.NaoEncontrado();
        Result<ResultadoPublicadoDoItem> lido = await resultadoPublicado
            .LerAsync(processoId, declarado.Item, vigente.Value.NumeroDaVersao, cancellationToken).ConfigureAwait(false);
        if (lido.IsFailure) return lido.Error;
        return lido.Value is ResultadoPublicadoDoItem.ComCalculo ? JaPublicado : null;
    }
}
