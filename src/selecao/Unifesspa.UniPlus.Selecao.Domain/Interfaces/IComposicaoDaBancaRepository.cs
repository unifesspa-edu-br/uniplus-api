namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface IComposicaoDaBancaRepository
{
    Task<IReadOnlyDictionary<Guid, string>> ObterNumerosDasPortariasAsync(Guid processoId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    Task<PortariaDeDesignacao?> ObterPortariaAsync(Guid processoId, string numeroNormalizado, CancellationToken cancellationToken);
    Task<Guid> GarantirPortariaAsync(PortariaDeDesignacao candidata, DateTimeOffset instante, CancellationToken cancellationToken);
    void Adicionar(DesignacaoNaBanca designacao);
    void AdicionarSubstituicao(SubstituicaoNaBanca substituicao);
    void Remover(DesignacaoNaBanca designacao);
    Task TravarParaDecidirAsync(Guid processoId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// Trava as bancas para escolher qual delas recebe um convocado, sempre na mesma ordem, para que dois pedidos não se bloqueiem.
    /// Quem designa integrantes espera. Exige transação aberta: sem ela, as travas não durariam até a gravação.
    /// </summary>
    Task TravarParaEncaminharAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    Task TravarParaRetiradaAsync(IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaLeituraAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarComposicaoEmMontagemAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarDesignacoesESubstituicoesAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
}
