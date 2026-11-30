namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados do catálogo cujos valores são modalidades, como a Application os lê do seed.</summary>
internal static class DadosDeModalidadeDeTeste
{
    /// <summary>A modalidade de concorrência e o grupo da convocação.</summary>
    public static DadosDeModalidade DoCatalogo { get; } = new(["MODALIDADE", "MODALIDADE_CONVOCACAO"], new Dictionary<string, string>(StringComparer.Ordinal));
}
