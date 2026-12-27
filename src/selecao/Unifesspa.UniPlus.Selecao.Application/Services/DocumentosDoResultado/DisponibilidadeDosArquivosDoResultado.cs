namespace Unifesspa.UniPlus.Selecao.Application.Services.DocumentosDoResultado;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Decide se um arquivo do documento ainda está disponível para abertura.</summary>
public sealed class DisponibilidadeDosArquivosDoResultado(
    IAtoDoProcessoRepository atos, IDocumentoAPublicarRepository gravados)
{
    private static readonly DomainError Apagado = new(
        PublicacaoDoResultadoErrorCodes.ArquivoApagado, "O arquivo não está mais disponível.");

    /// <summary>Retorna a recusa quando o arquivo gerado ou o assinado identificado não está mais disponível.</summary>
    public async Task<DomainError?> RecusaAsync(
        DocumentoDoResultado documento, ArquivoDoResultado arquivo, Guid? assinadoId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(documento);
        ArgumentNullException.ThrowIfNull(arquivo);
        Guid[] ids = [.. documento.Arquivos.Select(static item => item.DocumentoAPublicarId)];
        IReadOnlyList<DocumentoAPublicar> assinados = await gravados
            .ListarAssinadosDosArquivosAsync(documento.ProcessoSeletivoId, ids, cancellationToken).ConfigureAwait(false);
        IReadOnlySet<Guid> usados = await DocumentosUsadosAsync(documento.ProcessoSeletivoId, assinados, cancellationToken).ConfigureAwait(false);
        if (usados.Count > 0)
            return assinadoId is { } id ? (usados.Contains(id) ? null : Apagado) : (arquivo.Formato == FormatoDeDocumento.Pdf ? Apagado : null);
        return null;
    }

    internal async Task<IReadOnlySet<Guid>> DocumentosUsadosAsync(
        Guid processoId, IReadOnlyList<DocumentoAPublicar> assinados, CancellationToken cancellationToken)
    {
        Guid[] assinadosIds = [.. assinados.Select(static assinado => assinado.Id)];
        return await atos.ListarDocumentosJaUsadosAsync(processoId, assinadosIds, cancellationToken).ConfigureAwait(false);
    }
}
