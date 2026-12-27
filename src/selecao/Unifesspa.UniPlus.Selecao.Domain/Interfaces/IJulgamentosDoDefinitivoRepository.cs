namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

public interface IJulgamentosDoDefinitivoRepository
{
    void AdicionarVarios(IReadOnlyCollection<JulgamentoDoDefinitivo> julgamentos);

    Task<IReadOnlyList<(Guid InscricaoId, Guid JulgamentoId, Guid? ChamadaId)>> ListarDecididosDosPrazosAsync(
        IReadOnlyCollection<Guid> prazosIds, CancellationToken cancellationToken = default);

    /// <summary>Lista os recursos com julgamento incluído no definitivo publicado.</summary>
    /// <param name="atoId">O ato que publicou o definitivo, não uma correção: ela não grava vínculos, e a consulta por ela retorna vazia.</param>
    /// <param name="cancellationToken">Cancela a consulta.</param>
    Task<IReadOnlyList<RecursoComDefinitivoPublicado>> ListarRecursosComDefinitivoPublicadoAsync(
        Guid atoId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DecisaoPublicadaDoRecurso>> ListarDecisoesPublicadasAsync(
        Guid recursoId, IReadOnlyCollection<Guid> decisoesRecorridas, CancellationToken cancellationToken = default);
}
