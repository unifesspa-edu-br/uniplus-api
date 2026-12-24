namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Registra e consulta como as pessoas de cada análise são distribuídas entre as bancas. A análise é identificada pela primeira
/// banca que o edital declara para ela.
/// </summary>
/// <remarks>
/// A forma só decide o destino quando há mais de uma banca para a análise na chamada: com uma só, a pessoa vai para ela sem que a
/// forma seja consultada. Hoje contam as bancas declaradas no processo; o cadastro de bancas pela unidade passa a contar também
/// as cadastradas.
/// </remarks>
public interface IFormaDeEncaminhamentoRepository
{
    /// <summary>
    /// Bloqueia a primeira banca da análise até o fim da transação, para que uma definição e um encaminhamento, ou duas definições,
    /// não aconteçam ao mesmo tempo. Quem chama já bloqueou o processo.
    /// </summary>
    Task TravarAsync(Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken);

    /// <summary>
    /// A forma em vigor de cada análise pedida, sem rastreamento e na transação de quem chama. Há uma entrada para cada banca
    /// pedida: a análise sem definição recebe <see cref="FormaEmVigor.SemDefinicao"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, FormaEmVigor>> ObterEmVigorAsync(
        Guid processoId, IReadOnlyCollection<Guid> primeirasBancas, CancellationToken cancellationToken);

    /// <summary>As definições da análise, da mais recente à mais antiga, sem rastreamento.</summary>
    Task<IReadOnlyList<DefinicaoDaFormaDeEncaminhamento>> ListarMudancasAsync(
        Guid processoId, Guid primeiraBancaId, CancellationToken cancellationToken);

    /// <summary>Acrescenta a definição à transação atual.</summary>
    void Adicionar(DefinicaoDaFormaDeEncaminhamento definicao);
}
