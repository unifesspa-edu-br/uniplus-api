namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>Registros de recebimento de retornos de partes do envio.</summary>
public interface IRecebimentoDeParteDoEnvioRepository
{
    Task<RecebimentoDeParteDoEnvio?> ObterAsync(
        Guid geracaoDeEnvioId, int numeroDaParte, Guid importacaoId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecebimentoDeParteDoEnvio>> ListarDosEnviosAsync(
        IReadOnlyCollection<Guid> geracaoDeEnvioIds, CancellationToken cancellationToken = default);

    Task AdicionarAsync(RecebimentoDeParteDoEnvio recebimento, CancellationToken cancellationToken = default);
}
