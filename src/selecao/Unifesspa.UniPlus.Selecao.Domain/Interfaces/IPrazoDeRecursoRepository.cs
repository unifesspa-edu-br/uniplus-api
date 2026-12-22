namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Registra e consulta os prazos de recurso abertos pelos resultados preliminares publicados.</summary>
public interface IPrazoDeRecursoRepository
{
    /// <summary>Adiciona o prazo à transação atual.</summary>
    void Adicionar(PrazoDeRecurso prazo);

    /// <summary>Os prazos abertos no processo, sem rastreamento; o ato que abriu cada um os distingue.</summary>
    Task<IReadOnlyList<PrazoDeRecurso>> ListarDoProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
