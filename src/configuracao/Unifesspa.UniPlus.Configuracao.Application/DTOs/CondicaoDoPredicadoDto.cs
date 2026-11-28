namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using System.Text.Json;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Uma condição de predicado: fato, operador com código e rótulo no sentido do fato, e valor JSON.</summary>
public sealed record CondicaoDoPredicadoDto(string Fato, CodigoComRotulo<Operador> Operador, JsonElement Valor);
