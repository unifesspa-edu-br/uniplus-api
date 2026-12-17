namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Limita quantas consultas de conta pelo CPF cada pessoa faz por período, em todas as bancas e em todas as réplicas
/// da API. A contagem é da conta de quem consulta e não guarda CPF, índice de CPF nem a conta procurada.
/// </summary>
public interface ILimiteDeConsultasDeConta
{
    /// <summary>
    /// Reserva uma consulta para a conta de quem consulta, de uma só vez e sem deixar transação aberta: duas requisições
    /// simultâneas nunca consomem a mesma última consulta permitida.
    /// </summary>
    /// <param name="emissor">O emissor da identidade de quem consulta.</param>
    /// <param name="contaId">O identificador da conta de quem consulta.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task<ResultadoDaReservaDeConsulta> ReservarAsync(string emissor, string contaId, CancellationToken cancellationToken);
}
