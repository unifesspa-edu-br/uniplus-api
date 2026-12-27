namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;
using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>A decisão do recurso, sem dizer quem a registrou.</summary>
/// <param name="Sentido">Se o recurso foi decidido de forma favorável ou desfavorável.</param>
/// <param name="Motivo">O motivo do edital com que ele foi decidido.</param>
/// <param name="Justificativa">A justificativa de quem decidiu.</param>
/// <param name="DecididaEm">Quando a decisão foi registrada.</param>
/// <param name="ItensDoEdital">Os itens do edital descumpridos; ausente quando a decisão não cita nenhum.</param>
public sealed record DecisaoDoRecursoDto(
    CodigoComRotulo<SentidoDoMotivo> Sentido,
    MotivoDaDecisaoDoRecursoDto Motivo,
    string Justificativa,
    DateTimeOffset DecididaEm,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? ItensDoEdital)
{
    public override string ToString() => nameof(DecisaoDoRecursoDto);
}

/// <summary>O motivo do edital com que o recurso foi decidido.</summary>
public sealed record MotivoDaDecisaoDoRecursoDto(
    [property: Description("O identificador do motivo no cadastro.")] Guid Id,
    string Nome);
