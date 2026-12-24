namespace Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;

using System.Text.Json.Serialization;

/// <summary>A devolução que levou o cadastro de volta à análise.</summary>
/// <param name="Justificativa">O motivo informado por quem devolveu, para quem analisa saber o que rever.</param>
public sealed record UltimaDevolucaoDto(DateTimeOffset DevolvidaEm, string Justificativa)
{
    /// <summary>Quem devolveu o cadastro; só para quem conduz os trabalhos da banca.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public AvaliadorDoCadastroDto? DevolvidaPor { get; init; }

    public override string ToString() => nameof(UltimaDevolucaoDto);
}
