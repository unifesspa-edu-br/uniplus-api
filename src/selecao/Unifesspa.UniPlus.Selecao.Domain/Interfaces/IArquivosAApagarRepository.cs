namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>A agenda das chaves do armazenamento definitivo que a rotina de limpeza apaga depois da hora marcada.</summary>
public interface IArquivosAApagarRepository
{
    /// <summary>
    /// Agenda a remoção, a partir de <paramref name="limparApos"/>, de uma chave definitiva do arquivo do candidato no
    /// bucket definitivo. O bucket de envio não entra: a expiração dele cuida do que sobra.
    /// </summary>
    Task AgendarLimpezaAsync(string objectKey, DateTimeOffset limparApos, CancellationToken cancellationToken = default);

    /// <summary>Até <paramref name="limite"/> chaves agendadas cuja hora já passou em <paramref name="agora"/>, sem rastreamento.</summary>
    Task<IReadOnlyList<ArquivoAApagar>> ListarChavesVencidasAsync(DateTimeOffset agora, int limite, CancellationToken cancellationToken = default);

    /// <summary>Tira a chave da agenda depois de apagada do armazenamento.</summary>
    Task RemoverChaveAgendadaAsync(Guid id, CancellationToken cancellationToken = default);
}
