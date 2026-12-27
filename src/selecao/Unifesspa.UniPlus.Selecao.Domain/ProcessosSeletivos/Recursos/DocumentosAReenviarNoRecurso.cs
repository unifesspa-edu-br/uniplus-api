namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Os documentos que a pessoa anexa de novo no recurso contra a análise documental: os que o parecer publicado não aceitou, ainda que
/// seja com o mesmo arquivo. A tela e a conferência do envio usam esta mesma lista.
/// </summary>
/// <remarks>
/// Quem não concluiu o envio não tem parecer por documento, e o recurso não serve para entregar os documentos da habilitação.
/// As bancas que não decidem por documento também não produzem itens. O documento complementar do recurso é outra coisa e não
/// depende desta lista.
/// </remarks>
public static class DocumentosAReenviarNoRecurso
{
    /// <param name="exigencias">As exigências da versão do edital em que a pessoa foi avaliada.</param>
    /// <param name="itens">As decisões do parecer publicado; a lista devolvida mantém a ordem delas.</param>
    /// <exception cref="InvalidOperationException">Uma decisão aponta exigência que a versão não tem.</exception>
    public static IReadOnlyList<DocumentoAReenviarNoRecurso> Listar(
        IReadOnlyList<DocumentoExigido> exigencias, IReadOnlyList<ItemDoParecerPublicado> itens)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(itens);
        Dictionary<Guid, DocumentoExigido> daVersao = exigencias.ToDictionary(static exigencia => exigencia.Id);
        return [.. itens
            .Where(static item => item.Conteudo.Resultado is ResultadoDoItemDoParecer.NaoAceito)
            .Select(item => DoItem(item, Exigencia(daVersao, item.ExigenciaId)))];
    }

    // O parecer é registrado sobre as exigências da própria versão. Omitir o documento tiraria da pessoa o reenvio sem ninguém ver.
    private static DocumentoExigido Exigencia(Dictionary<Guid, DocumentoExigido> daVersao, Guid exigenciaId) =>
        daVersao.GetValueOrDefault(exigenciaId)
        ?? throw new InvalidOperationException($"O parecer decide a exigência {exigenciaId}, que a versão do edital não tem.");

    private static DocumentoAReenviarNoRecurso DoItem(ItemDoParecerPublicado item, DocumentoExigido exigencia) => new()
    {
        ItemDoParecerId = item.Conteudo.ItemDoParecerId,
        ExigenciaId = item.ExigenciaId,
        OcorrenciaId = item.OcorrenciaId,
        NomeDoDocumento = exigencia.TipoDocumentoNome,
        Resultado = item.Conteudo.Resultado,
        MotivoId = item.Conteudo.MotivoId,
        Texto = item.Conteudo.Texto,
        ItensDoEdital = item.Conteudo.ItensDoEdital,
        FormatosAceitos = LimitesDoArquivoNaExigencia.FormatosAceitosPor(exigencia),
        TamanhoMaximoBytes = LimitesDoArquivoNaExigencia.LimiteAnunciadoDe(exigencia),
    };
}
