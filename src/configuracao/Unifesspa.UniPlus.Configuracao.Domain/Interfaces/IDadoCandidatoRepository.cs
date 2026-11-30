namespace Unifesspa.UniPlus.Configuracao.Domain.Interfaces;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Escrita e leitura de manutenção do catálogo de dados do candidato (ADR-0136).</summary>
public interface IDadoCandidatoRepository
{
    /// <summary>O dado com os valores de domínio, rastreado para mutação.</summary>
    Task<DadoCandidato?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    Task<DadoCandidato?> ObterPorIdParaLeituraAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Lista paginada por cursor, com filtro opcional por origem e por ativo.</summary>
    Task<(IReadOnlyList<DadoCandidato> Itens, (string SortKey, Guid Id)? Anterior, (string SortKey, Guid Id)? Proximo)> ListarPaginadoAsync(
        string? afterSortKey,
        Guid? afterId, int limit, PaginationDirection direction, OrigemDado? origem, bool? ativo, CancellationToken cancellationToken);

    Task AdicionarAsync(DadoCandidato dado, CancellationToken cancellationToken);

    /// <summary>Se o código já é usado por algum dado, ativo ou não: o código nunca é reutilizado.</summary>
    Task<bool> CodigoExisteAsync(string codigo, CancellationToken cancellationToken);

    /// <summary>O catálogo inteiro, com os valores de domínio, sem rastreamento.</summary>
    Task<IReadOnlyList<DadoCandidato>> ListarTodosAsync(CancellationToken cancellationToken);

    /// <summary>A quantidade de valores de cada dado pedido, por código, lida do catálogo sem rastreamento; só os dados que existem.</summary>
    Task<IReadOnlyDictionary<string, QuantidadeDeValores>> ListarQuantidadesPorCodigoAsync(
        IReadOnlyCollection<string> codigos, CancellationToken cancellationToken);

    /// <summary>
    /// Dos ids pedidos, os dados pendentes de solicitação (criados ou com a proteção alterada e ainda fora de
    /// qualquer solicitação), rastreados para a solicitação os enviar.
    /// </summary>
    Task<IReadOnlyList<DadoCandidato>> ListarPendentesPorIdAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);

    /// <summary>Os dados que ainda não têm a proteção aprovada, sem rastreamento, por código.</summary>
    Task<IReadOnlyList<DadoCandidato>> ListarSemProtecaoAprovadaAsync(CancellationToken cancellationToken);

    /// <summary>Serializa, até o fim da transação, as escritas de regras padrão do catálogo.</summary>
    Task TravarRegrasPadraoParaEscritaAsync(CancellationToken cancellationToken);
}
