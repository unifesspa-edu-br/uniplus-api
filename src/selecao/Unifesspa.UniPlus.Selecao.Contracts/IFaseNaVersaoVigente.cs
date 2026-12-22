namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A fase de um processo como a versão vigente do edital a publica, para quem a conduz de outro módulo.</summary>
public interface IFaseNaVersaoVigente
{
    /// <summary>
    /// Impede que o processo seja retificado, ou que o prazo de uma chamada dele mude, até o fim da transação; vem antes das
    /// leituras que decidem a gravação. Convive com outra trava igual.
    /// </summary>
    Task TravarProcessoAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Trava de quem muda o que os outros já leram, como o prazo de uma chamada publicada: espera por quem travou com
    /// <see cref="TravarProcessoAsync"/> e faz essas pessoas esperarem. Precisa ser a primeira trava da transação sobre o
    /// processo: passar de uma para a outra, em duas transações ao mesmo tempo, trava as duas.
    /// </summary>
    Task TravarProcessoComExclusividadeAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);

    Task<Result<FaseNaVersaoVigente>> LerAsync(
        Guid processoSeletivoId, Guid faseId, DateTimeOffset instante, CancellationToken cancellationToken = default);

    /// <summary>
    /// Os formulários obrigatórios da fase que não teriam prazo de envio numa chamada publicada no instante informado,
    /// com o período informado (ADR-0187). Vazio quando todos podem ser enviados.
    /// </summary>
    Task<Result<IReadOnlyList<FormularioSemPrazoDeEnvio>>> FormulariosSemPrazoDeEnvioAsync(
        Guid processoSeletivoId,
        Guid faseId,
        DateTimeOffset publicacao,
        DateTimeOffset inicioDoEnvio,
        DateTimeOffset fimDoEnvio,
        CancellationToken cancellationToken = default);
}
