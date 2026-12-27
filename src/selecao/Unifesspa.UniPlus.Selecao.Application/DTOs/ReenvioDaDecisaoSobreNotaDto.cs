namespace Unifesspa.UniPlus.Selecao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Resultado do reenvio de uma decisão.</summary>
/// <param name="Resultado">O resultado da tentativa.</param>
/// <param name="Causa">A causa de a decisão não ter sido aplicada, quando houver.</param>
public sealed record ReenvioDaDecisaoSobreNotaDto(
    CodigoComRotulo<ResultadoDoReenvioDaDecisao> Resultado, CodigoComRotulo<CausaDaDecisaoPorAplicar>? Causa);
