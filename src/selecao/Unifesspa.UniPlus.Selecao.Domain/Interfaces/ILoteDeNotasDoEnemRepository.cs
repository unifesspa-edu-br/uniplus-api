namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>
/// Repositório dos lotes de importação das notas do ENEM. Só acrescenta: um lote é evidência
/// append-only, então não há caminho para atualizar ou apagar.
/// </summary>
public interface ILoteDeNotasDoEnemRepository
{
    Task AdicionarAsync(LoteDeNotasDoEnem lote, CancellationToken cancellationToken = default);

    /// <summary>Importação mais antiga do mesmo conteúdo no escopo, qualquer que seja a versão, sem ocorrências.</summary>
    Task<LoteDeNotasDoEnem?> ObterImportacaoDoMesmoArquivoAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo,
        string arquivoHash, CancellationToken cancellationToken = default);

    /// <summary>O lote do escopo com as ocorrências, sem rastreamento, ou nulo.</summary>
    Task<LoteDeNotasDoEnem?> ObterComOcorrenciasAsync(
        Guid processoSeletivoId,
        Guid etapaProcessoId,
        string edicaoCodigo,
        Guid loteId,
        CancellationToken cancellationToken = default);

    /// <summary>Os lotes do escopo, sem os filhos, do mais recente para o mais antigo.</summary>
    Task<IReadOnlyList<LoteDeNotasDoEnem>> ListarAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, CancellationToken cancellationToken = default);

    /// <summary>Dados das inscrições necessários para identificar suas opções.</summary>
    Task<IReadOnlyDictionary<Guid, InscritoDoLote>> ObterInscritosAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>Identificações das inscrições, para leitura autorizada.</summary>
    Task<IReadOnlyDictionary<Guid, IdentificacaoDoInscrito>> ObterIdentificacoesAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Por inscrição do lote, os códigos das áreas em que o candidato faltou, na ordem canônica das áreas.
    /// Só aparecem inscrições com ao menos uma área ausente.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ObterAusentesDoLoteAsync(
        Guid loteId, CancellationToken cancellationToken = default);

    /// <summary>Quantos inscritos têm ao menos uma área ausente, por lote.</summary>
    Task<IReadOnlyDictionary<Guid, int>> ContarAusentesPorLoteAsync(
        IReadOnlyCollection<Guid> loteIds, CancellationToken cancellationToken = default);
}

/// <summary>
/// A inscrição e a versão do formulário em que os nomes dos cursos escolhidos estão fixados.
/// </summary>
public sealed record InscritoDoLote(
    string? NumeroDeInscricao,
    Guid VersaoFormularioId,
    Guid? PrimeiraOpcao,
    Guid? SegundaOpcao);

/// <summary>Nome de exibição, nulo quando a inscrição não tem nome, e CPF mascarado.</summary>
public sealed record IdentificacaoDoInscrito(string? Nome, string CpfMascarado);
