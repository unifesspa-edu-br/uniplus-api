namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public interface IComposicaoDaBancaRepository
{
    Task<IReadOnlyDictionary<Guid, string>> ObterNumerosDasPortariasAsync(Guid processoId, IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken);
    void Adicionar(DesignacaoNaBanca designacao);
    void AdicionarSubstituicao(SubstituicaoNaBanca substituicao);
    Task<TextoSensivelCifrado> CifrarMotivoAsync(TextoSensivel motivo, CancellationToken cancellationToken);
    void Remover(DesignacaoNaBanca designacao);
    Task<ComposicaoDaBanca?> ObterParaMutacaoAsync(
        Guid processoId, Guid faseId, Guid? etapaId, Guid bancaId, CancellationToken cancellationToken);
}
