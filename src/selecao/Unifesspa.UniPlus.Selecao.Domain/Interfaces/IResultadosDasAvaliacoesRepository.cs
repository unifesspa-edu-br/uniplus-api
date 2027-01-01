namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um resultado de uma inscrição num preliminar publicado.</summary>
/// <param name="AtoId">O ato que publicou o preliminar.</param>
/// <param name="InscricaoId">A inscrição a que o resultado se refere.</param>
/// <param name="Origem">Se o resultado vem do parecer da banca ou da falta de envio.</param>
/// <param name="Avaliacao">A avaliação que sustenta o resultado; ausente quando a pessoa não concluiu o envio.</param>
public sealed record ResultadoPublicadoDaAvaliacao(
    Guid AtoId, Guid InscricaoId, OrigemDoResultadoDaAvaliacao Origem, AvaliacaoComParecerPublicado? Avaliacao,
    FaltaPublicadaDaAvaliacao? Falta = null)
{
    /// <summary>Se a falta de envio é o resultado da decisão informada.</summary>
    public bool RepresentaResultadoSemEnvio(TipoMotivoDeDecisao tipo) =>
        Origem == OrigemDoResultadoDaAvaliacao.SemEnvio && tipo == TipoMotivoDeDecisao.AnaliseDocumental;

    public override string ToString() => nameof(ResultadoPublicadoDaAvaliacao);
}

/// <summary>A avaliação, a banca e o registro da falta publicado.</summary>
public sealed record FaltaPublicadaDaAvaliacao(Guid AvaliacaoId, Guid BancaId, Guid PresencaId)
{
    public override string ToString() => nameof(FaltaPublicadaDaAvaliacao);
}

/// <summary>A avaliação, a banca que a fez e o parecer que valia na publicação.</summary>
public sealed record AvaliacaoComParecerPublicado(Guid AvaliacaoId, Guid BancaId, Guid ParecerId)
{
    public override string ToString() => nameof(AvaliacaoComParecerPublicado);
}

/// <summary>Registra o que sustenta cada resultado na publicação do preliminar da chamada.</summary>
public interface IResultadosDasAvaliacoesRepository
{
    /// <summary>Adiciona os resultados à transação atual, a mesma que grava o ato.</summary>
    void AdicionarVarios(IReadOnlyCollection<ResultadoDaAvaliacao> resultados);

    /// <summary>
    /// Se algum preliminar publicado registra que a pessoa não concluiu o envio desta convocação, e que por isso não houve o
    /// que avaliar.
    /// </summary>
    /// <remarks>Quem chama confere antes a autorização.</remarks>
    Task<bool> NaoConcluiuOEnvioAsync(Guid inscricaoId, Guid convocacaoId, CancellationToken cancellationToken);

    /// <summary>
    /// Os resultados das inscrições no preliminar informado, ainda que um ciclo posterior o tenha substituído. Uma inscrição tem uma linha
    /// por avaliação ou uma só pela falta de envio; a que não tem resultado não aparece.
    /// </summary>
    /// <remarks>
    /// O ato informado é a publicação original. A correção de um ato não grava resultados: quem tem a correção informa o ato
    /// original. Quem chama trava o processo e confere a autorização antes.
    /// </remarks>
    /// <exception cref="InvalidOperationException">O ato não é um preliminar da chamada publicado pelo processo.</exception>
    Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> ListarDoAtoAsync(
        Guid processoSeletivoId, Guid atoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken);

    /// <summary>Lista os resultados publicados da inscrição nos atos do processo.</summary>
    Task<IReadOnlyList<ResultadoPublicadoDaAvaliacao>> ListarDaInscricaoAsync(
        Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken);
}
