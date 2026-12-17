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
    Task<TextoSensivelCifrado> CifrarMotivoAsync(TextoSensivel motivo, CancellationToken cancellationToken);
    void Remover(DesignacaoNaBanca designacao);
    Task TravarParaRetiradaAsync(IReadOnlyCollection<Guid> bancas, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaLeituraAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarComposicaoEmMontagemAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
    Task<ComposicaoDaBanca?> ObterParaAlterarDesignacoesESubstituicoesAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
}
