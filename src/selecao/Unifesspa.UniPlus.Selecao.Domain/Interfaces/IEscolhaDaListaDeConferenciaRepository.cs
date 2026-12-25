namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Registra e consulta a lista de conferência que a unidade escolheu para cada análise. A análise é identificada pela primeira banca
/// que o edital declara para ela.
/// </summary>
public interface IEscolhaDaListaDeConferenciaRepository
{
    /// <summary>A escolha que vale para a análise, com os itens e sem rastreamento; nulo quando a unidade não escolheu.</summary>
    Task<EscolhaDaListaDeConferencia?> ObterUltimaAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken);

    /// <summary>
    /// A escolha que vale para cada análise pedida, pela primeira banca dela, com os itens e sem rastreamento. A análise sem escolha
    /// não tem entrada.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia>> ObterUltimasAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken);

    /// <summary>A escolha do identificador, mesmo que já tenha sido sucedida, com os itens e sem rastreamento.</summary>
    Task<EscolhaDaListaDeConferencia?> ObterPorIdAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Acrescenta a escolha à transação atual.</summary>
    void Adicionar(EscolhaDaListaDeConferencia escolha);
}
