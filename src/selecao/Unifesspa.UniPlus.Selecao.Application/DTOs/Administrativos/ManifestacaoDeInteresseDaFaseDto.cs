namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

/// <summary>A declaração publicada sobre a manifestação de interesse.</summary>
public sealed class ManifestacaoDeInteresseDaFaseDto
{
    /// <summary>A forma declarada, ou nulo quando não está prevista.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public required CodigoComRotulo<ManifestacaoDeInteresse>? ManifestacaoDeInteresse { get; init; }
}
