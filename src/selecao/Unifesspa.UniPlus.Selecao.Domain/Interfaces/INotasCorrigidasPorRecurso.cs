namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>A nota do ENEM que uma decisão favorável de recurso contra a classificação corrigiu.</summary>
/// <param name="InscricaoId">A inscrição de quem recorreu.</param>
/// <param name="Edicao">A edição do ENEM.</param>
/// <param name="Area">A área, com a nota corrigida e a situação da prova.</param>
/// <param name="DecisaoId">A decisão de recurso que corrigiu a nota.</param>
public sealed record NotaCorrigidaPorRecurso(Guid InscricaoId, EdicaoDoEnemDaNota Edicao, AreaDaAvaliacao Area, Guid DecisaoId)
{
    // A área, a nota e a situação da prova são dado pessoal e não aparecem.
    public override string ToString() => $"{nameof(NotaCorrigidaPorRecurso)} {{ InscricaoId = {InscricaoId}, DecisaoId = {DecisaoId} }}";
}

public interface INotasCorrigidasPorRecurso
{
    /// <summary>
    /// No máximo um item por inscrição, edição e área: a maior nota entre as decisões favoráveis do processo. No empate vale a
    /// decisão mais antiga.
    /// </summary>
    /// <exception cref="InvalidOperationException">Há decisão sobre nota sem o resultado em claro.</exception>
    Task<IReadOnlyList<NotaCorrigidaPorRecurso>> ListarAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default);
}
