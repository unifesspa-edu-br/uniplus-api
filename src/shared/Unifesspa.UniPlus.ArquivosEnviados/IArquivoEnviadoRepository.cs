namespace Unifesspa.UniPlus.ArquivosEnviados;

/// <summary>Repositório de arquivos enviados por URL pré-assinada.</summary>
public interface IArquivoEnviadoRepository
{
    /// <summary>
    /// Até <paramref name="limite"/> pendentes vencidos em <paramref name="agora"/>, do vencimento
    /// mais antigo para o mais recente, sem rastreamento.
    /// </summary>
    Task<IReadOnlyList<ArquivoPendenteVencido>> ListarPendentesVencidosAsync(
        DateTimeOffset agora, int limite, CancellationToken cancellationToken = default);

    /// <summary>Remove o registro se ainda estiver pendente e vencido em <paramref name="agora"/>.</summary>
    /// <returns><see langword="true"/> quando o registro foi removido.</returns>
    Task<bool> RemoverSePendenteVencidoAsync(
        Guid id,
        DateTimeOffset agora,
        CancellationToken cancellationToken = default);
}
