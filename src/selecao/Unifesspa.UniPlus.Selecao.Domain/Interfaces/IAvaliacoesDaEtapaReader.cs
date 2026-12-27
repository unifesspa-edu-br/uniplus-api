namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using System.Globalization;
using System.Text.Json.Serialization;

using Enums;

using ProcessosSeletivos.ClassificacaoDasInscricoes;

using ValueObjects;

public sealed record AreaDaAvaliacao(
    [property: JsonPropertyName("areaCodigo")] string AreaCodigo,
    [property: JsonPropertyName("nota")] decimal Nota,
    [property: JsonPropertyName("situacao")] SituacaoDaProvaNoEnem Situacao);

public sealed record EdicaoDoEnemDaNota(string Codigo, int Ano)
{
    public static EdicaoDoEnemDaNota De(string codigo)
    {
        if (!int.TryParse(codigo, NumberStyles.None, CultureInfo.InvariantCulture, out int ano))
            throw new ArgumentException("O código da edição do ENEM deve ser numérico.", nameof(codigo));
        return new EdicaoDoEnemDaNota(codigo, ano);
    }
}

/// <summary>
/// A nota da etapa de uma inscrição numa oferta de curso que ela concorre, como a classificação a lê.
/// Não expõe leiaute, hash nem número de inscrição no ENEM: quem classifica não conhece a origem do arquivo.
/// </summary>
/// <param name="VeioDeRecurso">A avaliação foi refeita com nota deferida em recurso.</param>
public sealed record AvaliacaoVigente(
    Guid InscricaoId,
    Guid OfertaCursoId,
    string GrupoAreaEnemCodigo,
    EdicaoDoEnemDaNota Edicao,
    SituacaoDaAvaliacao Situacao,
    MediaPonderada? Media,
    IReadOnlyList<AreaDaAvaliacao> Areas,
    bool VeioDeRecurso = false);

public sealed record AvaliacoesDaEtapaLidas(
    IReadOnlyList<AvaliacaoVigente> Apuradas,
    IReadOnlyList<ConflitoDaInscricao> Conflitos)
{
    public (IReadOnlyList<AvaliacaoVigente> Avaliacoes, IReadOnlyList<PendenciaNoCurso> Pendencias) AplicarPrecedenciaDoRecurso(
        IEnumerable<AvaliacaoVigente> adicionais, IEnumerable<PendenciaNoCurso> pendencias)
    {
        HashSet<(Guid, Guid, EdicaoDoEnemDaNota)> recursos = Apuradas.Where(static a => a.VeioDeRecurso)
            .Select(static a => (a.InscricaoId, a.OfertaCursoId, a.Edicao)).ToHashSet();
        return ([.. Apuradas.Concat(adicionais).Where(a => a.VeioDeRecurso || !recursos.Contains((a.InscricaoId, a.OfertaCursoId, a.Edicao)))],
            [.. pendencias.Where(p => !recursos.Contains((p.InscricaoId, p.OfertaCursoOrigemId, p.Edicao)))]);
    }
}

public sealed record ConflitoDaInscricao(Guid InscricaoId, EdicaoDoEnemDaNota Edicao);

/// <summary>
/// Contrato de leitura das avaliações da etapa, sem alterar ou apagar avaliações.
/// </summary>
public interface IAvaliacoesDaEtapaReader
{
    /// <summary>
    /// Apuradas contém avaliações da importação mais recente que contém a inscrição ou da avaliação
    /// mais recente de recurso, que prevalece para a mesma inscrição, oferta e edição escolhida.
    /// Conflitos contém inscrições com conflito vigente na edição escolhida, qualquer que seja o curso;
    /// quem usa a leitura resolve cada curso com a configuração publicada.
    /// Sem avaliação, a ausência significa que aguarda nota ou que a inscrição não concorre mais
    /// àquele curso, nunca nota zero.
    /// </summary>
    Task<AvaliacoesDaEtapaLidas> ListarAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
