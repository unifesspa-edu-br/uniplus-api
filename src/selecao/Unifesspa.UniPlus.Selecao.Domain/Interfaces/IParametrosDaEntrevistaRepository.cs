namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Registra e consulta os parâmetros das entrevistas de uma análise. A análise é identificada pela primeira banca que o edital
/// declara para ela.
/// </summary>
public interface IParametrosDaEntrevistaRepository
{
    /// <summary>A última definição da análise, sem rastreamento; nula quando a unidade não definiu nenhuma.</summary>
    Task<DefinicaoDosParametrosDaEntrevista?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken);

    /// <summary>A definição da análise que valia no instante, sem rastreamento; nula quando até ele a unidade não tinha definido nenhuma.</summary>
    Task<DefinicaoDosParametrosDaEntrevista?> ObterVigenteEmAsync(
        Guid processoId, Guid primeiraBancaId, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>A última definição de cada análise informada, sem rastreamento; a análise sem definição fica fora do resultado.</summary>
    Task<IReadOnlyDictionary<Guid, DefinicaoDosParametrosDaEntrevista>> ListarUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken);

    /// <summary>Acrescenta a definição à transação atual.</summary>
    void Adicionar(DefinicaoDosParametrosDaEntrevista definicao);
}
