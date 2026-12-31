namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Selecao.Application.DTOs.IndicacaoDaBanca;

/// <summary>Uma convocação encaminhada à banca que ainda não tem sessão.</summary>
/// <param name="ConvocacaoId">A convocação da pessoa.</param>
/// <param name="ChamadaId">A chamada da convocação.</param>
/// <param name="NumeroInscricao">O número da inscrição da pessoa.</param>
/// <param name="Nome">O nome de exibição da pessoa, o social quando ela o prefere.</param>
public sealed record ConvocacaoSemSessaoDto(
    Guid ConvocacaoId,
    Guid ChamadaId,
    string NumeroInscricao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Nome)
{
    /// <summary>A modalidade da convocação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public ModalidadeNaAnaliseDto? Modalidade { get; init; }

    /// <summary>Os tipos de deficiência declarados.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<TipoDeDeficienciaNaAnaliseDto>? Deficiencias { get; init; }

    /// <summary>O endereço para o convite da sessão.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Gmail { get; init; }

    /// <summary>Se o Gmail enviado foi confirmado.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? GmailConfirmado { get; init; }

    /// <summary>O curso da oferta da convocação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Curso { get; init; }

    /// <summary>A cidade do local da oferta da convocação.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CidadeDoLocalDeOferta { get; init; }

    // A impressão padrão do registro não mostra o número nem o nome.
    public override string ToString() => nameof(ConvocacaoSemSessaoDto);
}
