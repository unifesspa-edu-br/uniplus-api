namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

/// <summary>Os links das salas de uma sessão, para quem está designado à banca. O link que não foi informado não vem.</summary>
/// <param name="LinkDaEntrevista">A sala em que a pessoa convocada é ouvida.</param>
/// <param name="LinkDaDiscussao">A sala em que só a banca se reúne.</param>
public sealed record LinksDaSessaoDto(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LinkDaEntrevista,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? LinkDaDiscussao)
{
    // A impressão padrão do registro não mostra os links.
    public override string ToString() => nameof(LinksDaSessaoDto);
}
