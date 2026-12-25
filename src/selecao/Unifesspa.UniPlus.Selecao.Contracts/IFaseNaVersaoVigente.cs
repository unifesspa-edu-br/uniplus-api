namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A fase de um processo como a versão vigente do edital a publica, para quem a conduz de outro módulo.</summary>
public interface IFaseNaVersaoVigente
{
    /// <summary>
    /// Impede, até o fim da transação, que o processo seja retificado e que outra gravação mude o que esta leu, como o prazo
    /// de uma chamada publicada; quem lê o processo para gravar também espera. Precisa ser a primeira trava da transação sobre
    /// o processo: começar por uma mais fraca e passar a esta, em duas transações ao mesmo tempo, trava as duas.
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

    /// <summary>
    /// O máximo de pessoas do cadastro de reserva que a chamada convoca para as vagas informadas, pela versão vigente no
    /// instante (UNI-REQ-0354, UNI-REQ-0355); zero quando a chamada não tem reserva.
    /// </summary>
    Task<Result<long>> PessoasDaReservaAsync(
        Guid processoSeletivoId,
        Guid faseId,
        DateTimeOffset instante,
        int numeroDaChamada,
        int vagas,
        CancellationToken cancellationToken = default);
}
