namespace Unifesspa.UniPlus.Selecao.IntegrationTests.NotasDoEnem;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A unidade da fase é lida do texto gravado da versão, que não tem a fase que o cenário acrescenta: sem isto, ninguém poderia publicar os
/// itens dela.
/// </summary>
internal sealed class UnidadesComAFaseAcrescentada(IUnidadeDaFaseNaVersaoVigente gravadas, FaseCronograma acrescentada) : IUnidadeDaFaseNaVersaoVigente
{
    public Task<UnidadeDaFase?> DoItemPrevistoAsync(Guid processoId, Guid itemPrevistoId, CancellationToken cancellationToken = default) =>
        acrescentada.Produtos.Any(produto => produto.Id == itemPrevistoId)
            ? Task.FromResult<UnidadeDaFase?>(new(acrescentada.Id, UnidadesDeTeste.Cga.OrigemId))
            : gravadas.DoItemPrevistoAsync(processoId, itemPrevistoId, cancellationToken);

    public Task<UnidadeDaFase?> DaFaseAsync(Guid processoId, Guid faseId, CancellationToken cancellationToken = default) =>
        gravadas.DaFaseAsync(processoId, faseId, cancellationToken);

    public Task<UnidadeDaFase?> DaEtapaAsync(Guid processoId, Guid etapaId, CancellationToken cancellationToken = default) =>
        gravadas.DaEtapaAsync(processoId, etapaId, cancellationToken);

    public Task<IReadOnlyList<FaseDaVersaoPublicada>> DoProcessoAsync(Guid processoId, CancellationToken cancellationToken = default) =>
        gravadas.DoProcessoAsync(processoId, cancellationToken);
}
