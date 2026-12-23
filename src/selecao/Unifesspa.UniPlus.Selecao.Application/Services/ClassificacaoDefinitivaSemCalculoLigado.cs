namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>
/// Nenhum ato publicado aponta para um cálculo da classificação, e por isso não há resultado de onde convocar: quem
/// lê recebe sempre <see cref="SituacaoDoDefinitivo.SemDefinitivo"/> e recusa, e ninguém tem modalidade ou pedido do FADA a
/// informar.
/// </summary>
internal sealed class ClassificacaoDefinitivaSemCalculoLigado : IClassificacaoDefinitivaPublicada
{
    public Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        Task.FromResult(new DefinitivoPublicado(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null));

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesConcorridasAsync(
        Guid processoSeletivoId,
        Guid ofertaCursoId,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<string>>>(new Dictionary<Guid, IReadOnlyList<string>>());

    public Task<IReadOnlyDictionary<Guid, bool>> SolicitacoesDoFadaAsync(
        Guid processoSeletivoId,
        string dadoDeElegibilidade,
        IReadOnlyCollection<Guid> inscricaoIds,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, bool>>(new Dictionary<Guid, bool>());
}
