namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>Repositório do registro das gerações do arquivo de envio ao INEP. Só acrescenta.</summary>
public interface IGeracaoDeEnvioAoInepRepository
{
    Task AdicionarAsync(GeracaoDeEnvioAoInep geracao, CancellationToken cancellationToken = default);

    Task<GeracaoDeEnvioAoInep?> ObterAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, Guid geracaoId, CancellationToken cancellationToken = default);

    Task<Guid?> ObterIdDoEnvioAtualAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, CancellationToken cancellationToken = default);

    /// <summary>As gerações do escopo com suas partes, da mais recente para a mais antiga, pela ordem de registro.</summary>
    Task<IReadOnlyList<GeracaoDeEnvioAoInep>> ListarAsync(
        Guid processoSeletivoId, Guid etapaProcessoId, string edicaoCodigo, CancellationToken cancellationToken = default);
}
