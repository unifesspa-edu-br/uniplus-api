namespace Unifesspa.UniPlus.Infrastructure.Core.Errors;

using System.Text.Json.Serialization;

/// <summary>Posição da causa no arquivo enviado, com índices a partir de 1.</summary>
public sealed record PosicaoNoArquivoNoFio(
    [property: JsonPropertyName("linha")] int Linha,
    [property: JsonPropertyName("coluna"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Coluna);
