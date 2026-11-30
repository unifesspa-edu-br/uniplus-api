namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Uma condição de predicado: dado, operador com código e rótulo no sentido do dado, e valor JSON.</summary>
public sealed record CondicaoDoPredicadoDto(string Dado, CodigoComRotulo<Operador> Operador, JsonElement Valor);
