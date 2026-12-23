namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Entities;

/// <summary>Um rascunho como está no banco.</summary>
/// <param name="Rascunho">O registro, sem rastreamento.</param>
/// <param name="Versao">A versão da linha, que muda a cada gravação.</param>
public sealed record RascunhoLido(RascunhoDaConferencia Rascunho, string Versao);

/// <summary>As marcações salvas de quem está com um cadastro.</summary>
public interface IRascunhosDaConferenciaRepository
{
    /// <summary>O rascunho da atribuição como está no banco, mesmo que o escopo já o tenha carregado.</summary>
    Task<RascunhoLido?> LerAsync(Guid atribuicaoId, CancellationToken cancellationToken);

    /// <summary>O rascunho da atribuição, rastreado para gravação.</summary>
    Task<RascunhoDaConferencia?> ObterParaGravarAsync(Guid atribuicaoId, CancellationToken cancellationToken);

    /// <summary>A versão da linha de um rascunho rastreado, depois de lido ou de gravado.</summary>
    string VersaoDe(RascunhoDaConferencia rascunho);

    void Adicionar(RascunhoDaConferencia rascunho);

    /// <summary>Apaga os rascunhos de todas as atribuições do cadastro, na transação em curso.</summary>
    Task ApagarDaAvaliacaoAsync(Guid avaliacaoId, CancellationToken cancellationToken);
}
