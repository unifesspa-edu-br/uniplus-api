namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;

/// <summary>
/// Diz quais fases da versão publicada vigente do processo já começaram em <c>agora</c>: pela janela publicada, pelo
/// primeiro ato ou pelo primeiro registro da fase, o que vier primeiro. A fase encerrada conta como iniciada.
/// </summary>
public interface IFasesIniciadasDoProcesso
{
    /// <summary>A apuração das fases para o instante informado.</summary>
    Task<InicioDasFases> ObterInicioAsync(Guid processoId, DateTimeOffset agora, CancellationToken cancellationToken = default);

    /// <summary>As fases iniciadas, identificadas pelo tipo de fase de origem; vazio quando o processo não tem versão publicada.</summary>
    Task<FasesIniciadas> ObterAsync(Guid processoId, DateTimeOffset agora, CancellationToken cancellationToken = default);

    /// <summary>
    /// As fases iniciadas no instante que o próprio leitor lê do relógio, devolvido junto. Quem decide depois de uma
    /// trava chama este método, para que o instante seja o posterior à espera.
    /// </summary>
    Task<FasesIniciadasNoInstante> ObterAgoraAsync(Guid processoId, CancellationToken cancellationToken = default);
}
