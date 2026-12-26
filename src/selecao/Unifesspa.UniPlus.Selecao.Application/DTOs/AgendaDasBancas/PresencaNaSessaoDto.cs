namespace Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;

using System.Text.Json.Serialization;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>O registro que vale para uma pessoa da sessão.</summary>
/// <param name="Situacao">Se a pessoa compareceu ou faltou.</param>
/// <param name="Motivo">O motivo do edital; só vem na falta.</param>
/// <param name="RegistradaEm">Quando o registro foi feito.</param>
/// <param name="Corrigida">Se o registro corrigiu outro.</param>
public sealed record PresencaNaSessaoDto(
    CodigoComRotulo<SituacaoDaPresenca> Situacao,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] MotivoDaPresencaDto? Motivo,
    DateTimeOffset RegistradaEm,
    bool Corrigida)
{
    // A impressão padrão do registro não mostra a situação.
    public override string ToString() => nameof(PresencaNaSessaoDto);
}

/// <param name="Id">O motivo, pelo identificador com que ele é informado no registro da falta.</param>
/// <param name="Descricao">O texto do motivo no edital da chamada.</param>
public sealed record MotivoDaPresencaDto(Guid Id, string Descricao)
{
    // A impressão padrão do registro não mostra o motivo.
    public override string ToString() => nameof(MotivoDaPresencaDto);
}
