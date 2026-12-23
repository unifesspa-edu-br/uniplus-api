namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>O resultado definitivo publicado de um processo, para quem convoca a partir dele em outro módulo.</summary>
public interface IClassificacaoDefinitivaPublicada
{
    /// <summary>O resultado definitivo publicado, ou por que não há de onde convocar.</summary>
    Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
