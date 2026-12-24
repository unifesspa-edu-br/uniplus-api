namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Diz que análises de uma fase não têm banca para as pessoas convocadas, para quem publica a chamada em outro módulo.</summary>
public interface IAnalisesSemBancaDosConvocados
{
    /// <summary>
    /// As análises sem banca para as modalidades dadas, pela versão da configuração informada e pela composição que as bancas têm no
    /// instante. Só considera as modalidades: a etapa que depende de resposta da inscrição conta como análise por que a pessoa pode
    /// passar. Nula quando a versão ou a fase não pode ser lida.
    /// </summary>
    Task<AnalisesSemBanca?> ApurarAsync(
        Guid processoSeletivoId,
        Guid faseId,
        Guid versaoConfiguracaoId,
        IReadOnlyCollection<string> modalidades,
        DateTimeOffset instante,
        CancellationToken cancellationToken = default);
}
