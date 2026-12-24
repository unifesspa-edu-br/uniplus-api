namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Uma sessão da própria pessoa convocada: quando é e como participar.</summary>
/// <param name="NomeDaEtapa">A etapa da sessão, pelo nome que o edital lhe dá.</param>
/// <param name="Inicio">O início da sessão.</param>
/// <param name="Termino">O término da sessão.</param>
/// <param name="Forma">A forma da sessão.</param>
/// <param name="Link">O link da sala; só vem na videoconferência, quando já foi informado.</param>
/// <param name="Local">O local; só vem na sessão presencial.</param>
public sealed record SessaoDaInscricaoDto(
    string NomeDaEtapa,
    DateTimeOffset Inicio,
    DateTimeOffset Termino,
    CodigoComRotulo<FormaDaSessao> Forma,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Link,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Local)
{
    // A impressão padrão do registro não mostra o link.
    public override string ToString() => nameof(SessaoDaInscricaoDto);
}
