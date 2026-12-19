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
public sealed record AvaliacaoVigente(
    Guid InscricaoId,
    Guid OfertaCursoId,
    string GrupoAreaEnemCodigo,
    EdicaoDoEnemDaNota Edicao,
    SituacaoDaAvaliacao Situacao,
    MediaPonderada? Media,
    IReadOnlyList<AreaDaAvaliacao> Areas);

/// <summary>
/// O contrato de leitura das avaliações da etapa. Só leitura: nenhum caminho altera ou apaga uma
/// avaliação.
/// </summary>
public interface IAvaliacoesDaEtapaReader
{
    /// <summary>
    /// Uma avaliação por inscrição, oferta e edição escolhida na inscrição, da importação mais recente
    /// que contém a inscrição, para as ofertas a que ela ainda concorre. A escolha da edição para o
    /// cálculo não é feita nesta leitura. Inscrição enviada depois da importação não aparece:
    /// a ausência significa "aguarda importação", nunca nota zero. A falta de nota aparece como situação.
    /// </summary>
    Task<IReadOnlyList<AvaliacaoVigente>> ListarVigentesAsync(
        Guid etapaProcessoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default);
}
