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
    /// Trava as bancas, sempre na mesma ordem e num só comando, para que dois pedidos não se bloqueiem: ao escolher qual delas recebe um
    /// convocado, ao confirmar a composição, ao registrar substituição e ao mudar ou encerrar o cadastro delas. Quem designa integrantes
    /// espera. Exige transação aberta: sem ela, as travas não durariam até a gravação.
    /// </summary>
    Task TravarParaEncaminharAsync(Guid processoId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    Task TravarParaRetiradaAsync(IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    /// <summary>
    /// As designações e as substituições da banca, sem conferir se a configuração em edição ainda a tem em alguma fase ou etapa.
    /// Serve a quem já conferiu a banca na versão publicada.
    /// </summary>
    Task<ComposicaoDaBanca> ObterDaBancaAsync(Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaLeituraAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);

    /// <summary>
    /// A composição de cada banca informada que está na fase ou na etapa, por banca; a que não está fica de fora. Lê todas juntas, com a
    /// mesma quantidade de consultas para uma ou para muitas.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, ComposicaoDaBanca>> ListarParaLeituraAsync(
        Guid processoId, Guid faseId, Guid? etapaId, IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarComposicaoEmMontagemAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarDesignacoesESubstituicoesAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
}
