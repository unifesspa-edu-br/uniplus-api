namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Remove as contagens de consulta de conta cujo período já venceu. É uma rotina de manutenção: a consulta de conta não
/// depende dela.
/// </summary>
public interface IRemocaoDosLimitesDeConsultaVencidos
{
    /// <summary>
    /// Remove as contagens cujo período já venceu. Pode rodar ao mesmo tempo que as reservas e em mais de uma réplica: a
    /// conta que consulta de novo depois do vencimento recomeça do zero, com ou sem a remoção.
    /// </summary>
    /// <returns>Quantas contagens vencidas foram removidas.</returns>
    Task<int> RemoverVencidosAsync(CancellationToken cancellationToken);
}
