namespace Unifesspa.UniPlus.Selecao.Infrastructure.ApiAcademica;

using System.Text.Json.Serialization;

/// <summary>O corpo enviado à API acadêmica, com os CPFs só em dígitos; o texto do objeto não os imprime.</summary>
internal sealed record ConsultaDeVinculoRequest([property: JsonPropertyName("cpfs")] IReadOnlyList<string> Cpfs)
{
    public override string ToString() => nameof(ConsultaDeVinculoRequest);
}
