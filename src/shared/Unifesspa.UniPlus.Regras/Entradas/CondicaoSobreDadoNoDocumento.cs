namespace Unifesspa.UniPlus.Regras.Entradas;

using System.Text.Json;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Uma comparação declarada no documento.</summary>
public sealed record CondicaoSobreDadoNoDocumento(string? CodigoDoDado, [property: AceitaCodigosDe<Operador>] string? Operador, JsonElement? Valor);
