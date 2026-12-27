namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using ValueObjects;

/// <summary>
/// As inscrições enviadas de um processo que escolheram uma edição do ENEM. Rascunho e inscrição
/// cancelada não contam.
/// </summary>
public interface IInscritosDaEdicaoDoEnem
{
    /// <summary>Edições escolhidas por uma inscrição enviada.</summary>
    Task<IReadOnlyList<string>> ListarEdicoesDaInscricaoAsync(
        Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>Cursos escolhidos por uma inscrição enviada.</summary>
    Task<IReadOnlyList<Guid>> ListarCursosDaInscricaoAsync(
        Guid processoSeletivoId, Guid inscricaoId, CancellationToken cancellationToken = default);

    /// <summary>As inscrições da edição, identificadas pelo índice cego do CPF, sem decifrar nada.</summary>
    Task<IReadOnlyList<InscritoDaEdicao>> ListarAsync(
        Guid processoSeletivoId, string edicaoCodigo, CancellationToken cancellationToken = default);

    /// <summary>Identificadores ordenados para dividir o envio sem decifrar CPFs.</summary>
    Task<IReadOnlyList<Guid>> ListarIdsDasInscricoesAsync(
        Guid processoSeletivoId, string edicaoCodigo, CancellationToken cancellationToken = default);

    /// <summary>Índices cegos distintos das inscrições pedidas, independentemente da situação atual.</summary>
    Task<IReadOnlyList<IndiceCegoDoCpf>> ListarIndicesDasInscricoesAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

    /// <summary>CPFs únicos e ordenados para montar uma parte do envio.</summary>
    Task<IReadOnlyList<string>> ListarCpfsDasInscricoesAsync(
        IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);

}
