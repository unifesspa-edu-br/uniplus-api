namespace Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using System.Globalization;

using Enums;

using ValueObjects;

public sealed record AreaDaAvaliacao(string AreaCodigo, decimal Nota, SituacaoDaProvaNoEnem Situacao);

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
    IReadOnlyList<ConflitoDaInscricao> Conflitos);

public sealed record ConflitoDaInscricao(Guid InscricaoId, EdicaoDoEnemDaNota Edicao);

/// <summary>
/// Contrato de leitura das avaliações da etapa, sem alterar ou apagar avaliações.
/// </summary>
public interface IAvaliacoesDaEtapaReader
{
    /// <summary>
    /// Apuradas contém avaliações apuradas da importação mais recente que contém a inscrição,
    /// para ofertas a que ela ainda concorre, uma por inscrição, oferta e edição escolhida.
    /// Conflitos contém inscrições com conflito vigente na edição escolhida, qualquer que seja o curso;
    /// quem usa a leitura resolve cada curso com a configuração publicada.
    /// Inscrição enviada depois da importação não aparece. A ausência significa que aguarda
    /// importação ou que a inscrição não concorre mais àquele curso, nunca nota zero.
    /// </summary>
    Task<AvaliacoesDaEtapaLidas> ListarAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
