namespace Unifesspa.UniPlus.Regras.Services;

using System.Text.Json;

using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// A modalidade de concorrência do candidato: o dado derivado que une as regras de aplicabilidade das
/// modalidades ofertadas pelo processo (UNI-REQ-0076, ADR-0144).
/// </summary>
public static class ModalidadeDoCandidato
{
    /// <summary>O dado derivado da modalidade de concorrência.</summary>
    public const string Dado = "MODALIDADE";

    /// <summary>O dado derivado da modalidade de concorrência na 2ª opção de curso.</summary>
    public const string DadoSegundaOpcao = "MODALIDADE_SEGUNDA_OPCAO";

    /// <summary>A modalidade em que o candidato foi convocado, conhecida só depois do resultado final.</summary>
    public const string DadoDaConvocacao = "MODALIDADE_CONVOCACAO";

    /// <summary>Só o dado da modalidade em que o candidato foi convocado, que não vem das respostas dele.</summary>
    public static Dictionary<string, DadoResolvido> SoAModalidade(string modalidade) =>
        new(StringComparer.Ordinal) { [DadoDaConvocacao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(modalidade)) };
}
