namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Grava e lê os documentos do resultado. Não autoriza: quem chama já decidiu a permissão antes de qualquer leitura (ADR-0078).</summary>
public interface IDocumentosDoResultadoRepository
{
    /// <summary>Adiciona o documento à transação atual.</summary>
    void Adicionar(DocumentoDoResultado documento);

    /// <summary>O documento como está gravado, com os assinantes, sem trava, sem rastreamento e sem os arquivos; nulo quando não existe.</summary>
    Task<DocumentoDoResultado?> ObterAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// O documento do item do edital gerado de um cálculo da classificação, de qualquer ciclo, com os arquivos e os assinantes, sem trava nem
    /// rastreamento; nulo quando não existe, é de outro item ou processo ou saiu de outra origem.
    /// </summary>
    Task<DocumentoDoResultado?> ObterDeCalculoDoItemAsync(
        Guid processoSeletivoId, string itemDoEdital, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// O último documento pedido para o item no ciclo e gerado de um cálculo da classificação, em qualquer situação, com os assinantes, sem
    /// trava, sem rastreamento e sem os arquivos; nulo quando nenhum foi pedido.
    /// </summary>
    Task<DocumentoDoResultado?> ObterUltimoDeCalculoNoCicloAsync(OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default);

    /// <summary>O último documento pedido pela chamada para o item, com arquivos e assinantes, sem rastreamento; nulo quando não há.</summary>
    Task<DocumentoDoResultado?> ObterUltimoDaChamadaAsync(
        Guid processoSeletivoId, Guid chamadaId, string itemDoEdital, CancellationToken cancellationToken = default);

    /// <summary>O documento da chamada para o item, com arquivos e assinantes, sem rastreamento; nulo quando não existe.</summary>
    Task<DocumentoDoResultado?> ObterDaChamadaAsync(
        Guid processoSeletivoId, Guid chamadaId, string itemDoEdital, Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// O documento para terminar a geração, com a linha travada até o fim da transação: de duas execuções da mesma geração, a segunda só o lê
    /// depois que a primeira terminou. Nulo quando não existe. Exige transação aberta e vem com os assinantes e sem os arquivos.
    /// </summary>
    /// <remarks>O contexto não pode já ter lido o documento com rastreamento, porque devolveria a situação de antes da trava.</remarks>
    Task<DocumentoDoResultado?> ObterParaAlteracaoAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// O documento que vale na lista, em geração ou pronto, com a linha travada até o fim da transação; nulo quando não há. A lista é o item e o
    /// ciclo, do processo na origem de um cálculo, qualquer que seja o cálculo, e da chamada na origem de uma chamada. O banco não aceita
    /// dois. Exige transação aberta e vem sem os arquivos e sem os assinantes.
    /// </summary>
    /// <remarks>Quem o encerra grava a mudança antes de adicionar o documento novo, porque o banco não aceita os dois ao mesmo tempo.</remarks>
    Task<DocumentoDoResultado?> ObterVigenteDaListaParaAlteracaoAsync(
        OrigemDoDocumento origem, OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default);

    /// <summary>O documento vigente da lista, com trava, arquivos e assinantes; nulo quando não há. Exige transação aberta.</summary>
    Task<DocumentoDoResultado?> ObterVigenteDaListaComArquivosAsync(
        OrigemDoDocumento origem, OcorrenciaDoItemDoEdital item, CancellationToken cancellationToken = default);
}
