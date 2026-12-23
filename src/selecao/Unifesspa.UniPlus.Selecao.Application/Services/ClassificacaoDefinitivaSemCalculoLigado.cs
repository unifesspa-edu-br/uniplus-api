namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Nenhum ato publicado aponta para um cálculo da classificação, e por isso não há resultado de onde convocar: quem
/// lê recebe sempre <see cref="SituacaoDoDefinitivo.SemDefinitivo"/> e recusa.
/// </summary>
internal sealed class ClassificacaoDefinitivaSemCalculoLigado : IClassificacaoDefinitivaPublicada
{
    public Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));
}
