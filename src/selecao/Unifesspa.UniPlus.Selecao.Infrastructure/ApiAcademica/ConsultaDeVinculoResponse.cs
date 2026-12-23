namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using System.Text.Json.Serialization;

/// <summary>
/// A resposta da API acadêmica. Os campos são obrigatórios na leitura: sem isso, um campo ausente seria lido como falta de
/// vínculo.
/// </summary>
internal sealed record ConsultaDeVinculoResponse
{
    [JsonRequired]
    [JsonPropertyName("resultados")]
    public IReadOnlyList<VinculoNaPosicao?>? Resultados { get; init; }
}

/// <summary>Se a pessoa do CPF enviado nesta posição, a partir de zero, tem vínculo ativo.</summary>
internal sealed record VinculoNaPosicao
{
    [JsonRequired]
    [JsonPropertyName("posicao")]
    public int Posicao { get; init; }

    [JsonRequired]
    [JsonPropertyName("possuiVinculoAtivoDeGraduacao")]
    public bool PossuiVinculoAtivoDeGraduacao { get; init; }
}
