namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>A agenda das chaves do armazenamento definitivo que a rotina de limpeza apaga depois da hora marcada.</summary>
public interface IArquivosAApagarRepository
{
    /// <summary>
    /// Agenda a remoção, a partir de <paramref name="limparApos"/>, de uma chave do bucket definitivo: de arquivo do candidato ou de
    /// arquivo do resultado gerado pelo sistema. O bucket de envio não entra: a expiração dele cuida do que sobra.
    /// </summary>
    Task AgendarLimpezaAsync(string objectKey, DateTimeOffset limparApos, CancellationToken cancellationToken = default);

    /// <summary>Até <paramref name="limite"/> chaves agendadas cuja hora já passou em <paramref name="agora"/>, sem rastreamento.</summary>
    Task<IReadOnlyList<ArquivoAApagar>> ListarChavesVencidasAsync(DateTimeOffset agora, int limite, CancellationToken cancellationToken = default);

    /// <summary>As remoções agendadas para as chaves, vencidas ou não, sem rastreamento. A chave que não está na agenda não aparece.</summary>
    Task<IReadOnlyList<ArquivoAApagar>> ListarDasChavesAsync(IReadOnlyCollection<string> chaves, CancellationToken cancellationToken = default);

    /// <summary>Tira a chave da agenda, depois de apagada do armazenamento ou porque o arquivo passou a ser usado.</summary>
    Task RemoverChaveAgendadaAsync(Guid id, CancellationToken cancellationToken = default);
}
