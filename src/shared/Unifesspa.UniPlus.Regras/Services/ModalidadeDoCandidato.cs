namespace Unifesspa.UniPlus.Regras.Services;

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
}
