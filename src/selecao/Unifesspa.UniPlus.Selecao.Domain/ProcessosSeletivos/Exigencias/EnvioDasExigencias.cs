namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// De qual exigência vem o arquivo de cada exigência documental, contando a que usa o arquivo enviado em outra (ADR-0072,
/// UNI-REQ-0665).
/// </summary>
/// <remarks>
/// Só decide de onde vem o arquivo. Se a exigência vale para a pessoa, quantas apresentações ela pede e como elas se distinguem
/// continua com a avaliação da comprovação, pelas condições e pela regra da própria exigência. Os formatos aceitos são os da
/// exigência que recebe o envio, e por isso não são conferidos de novo aqui.
/// </remarks>
public static class EnvioDasExigencias
{
    /// <summary>
    /// A exigência em que a pessoa envia o arquivo de <paramref name="exigencia"/>: a indicada, ou ela mesma quando não indica
    /// nenhuma. A indicada que não está na lista, como na prévia de um rascunho, também devolve a própria.
    /// </summary>
    /// <param name="exigencias">Todas as exigências da configuração: a indicada é procurada entre elas.</param>
    public static DocumentoExigido QueRecebeOArquivoDe(IReadOnlyCollection<DocumentoExigido> exigencias, DocumentoExigido exigencia)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(exigencia);
        return exigencia.ExigenciaDeEnvioChave is { } chave
            ? exigencias.FirstOrDefault(candidata => candidata.Chave == chave) ?? exigencia
            : exigencia;
    }

    /// <param name="exigencias">Todas as exigências da configuração: a indicada é procurada entre elas.</param>
    /// <param name="enviadas">O que foi enviado em cada exigência (<c>DocumentoExigido.Id</c>).</param>
    /// <returns>
    /// As apresentações por exigência. A que usa o arquivo de outra tem só as da indicada, e nenhuma quando a indicada não tem.
    /// As demais não mudam.
    /// </returns>
    public static IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> ApresentacoesDeCadaExigencia(
        IReadOnlyCollection<DocumentoExigido> exigencias,
        IReadOnlyDictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviadas)
    {
        ArgumentNullException.ThrowIfNull(exigencias);
        ArgumentNullException.ThrowIfNull(enviadas);

        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> deCadaExigencia = new(enviadas);
        foreach (DocumentoExigido dependente in exigencias.Where(static e => e.ExigenciaDeEnvioChave is not null))
        {
            // Lê o que foi enviado, e não o resultado em montagem: o arquivo não passa de uma exigência a outra em cadeia.
            deCadaExigencia[dependente.Id] = enviadas.GetValueOrDefault(QueRecebeOArquivoDe(exigencias, dependente).Id, []);
        }

        return deCadaExigencia;
    }
}
