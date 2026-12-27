namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>Registra e consulta os prazos de recurso abertos pelos resultados preliminares publicados.</summary>
public interface IPrazoDeRecursoRepository
{
    /// <summary>Adiciona o prazo à transação atual.</summary>
    void Adicionar(PrazoDeRecurso prazo);

    /// <summary>O prazo, só se ele é do processo informado; sem rastreamento.</summary>
    Task<PrazoDeRecurso?> ObterDoProcessoAsync(Guid processoSeletivoId, Guid prazoId, CancellationToken cancellationToken = default);

    /// <summary>Os prazos abertos no processo, sem rastreamento; o ato que abriu cada um os distingue.</summary>
    Task<IReadOnlyList<PrazoDeRecurso>> ListarDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// O prazo em que cada decisão recorrida foi contestada, pelo identificador dela. Decisões do mesmo recurso têm o mesmo prazo.
    /// </summary>
    /// <exception cref="InvalidOperationException">Alguma das decisões recorridas não existe.</exception>
    Task<IReadOnlyDictionary<Guid, PrazoDaDecisaoRecorrida>> ObterPrazosDasDecisoesAsync(
        IReadOnlyCollection<Guid> decisoesRecorridasIds, CancellationToken cancellationToken = default);
}
