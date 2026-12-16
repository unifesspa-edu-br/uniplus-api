namespace Unifesspa.UniPlus.Testes.Compartilhado;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Os dados do catálogo cujos valores são modalidades, como a Application os lê do seed.</summary>
internal static class DadosDeModalidadeDeTeste
{
    public static IReadOnlyDictionary<string, DadoDoCandidatoCitado> Citados { get; } =
        new Dictionary<string, DadoDoCandidatoCitado>(StringComparer.Ordinal)
        {
            ["MODALIDADE"] = Dado("MODALIDADE"),
            ["MODALIDADE_CONVOCACAO"] = Dado("MODALIDADE_CONVOCACAO"),
        };

    private static DadoDoCandidatoCitado Dado(string codigo) => new(
        new DadoDoCatalogo(codigo, codigo, TipoDoDado.Opcao, codigo == "MODALIDADE" ? QuantidadeDeValores.VariosValores : QuantidadeDeValores.ValorUnico,
            OrigemDado.Calculado, "", FonteValoresDado.Modalidade, EscopoDado.Candidato, true, [], true),
        new CopiaDoItemNoCatalogo(OrigemValoresColeta.Catalogo, null, "", "", "", "", null));

    /// <summary>A modalidade de concorrência e o grupo da convocação.</summary>
    public static DadosDeModalidade DoCatalogo { get; } = new(["MODALIDADE", "MODALIDADE_CONVOCACAO"], new Dictionary<string, string>(StringComparer.Ordinal));
}
