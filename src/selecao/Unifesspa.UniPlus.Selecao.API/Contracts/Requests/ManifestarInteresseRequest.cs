namespace Unifesspa.UniPlus.Selecao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>A chamada em que o candidato confirma o interesse.</summary>
public sealed record ManifestarInteresseRequest(
    [property: ObrigatorioNoContrato, Description("Obrigatório; ausente, nulo ou menor que 1 é recusado (422). É o número de uma das chamadas que a consulta lista.")]
    int? NumeroDaChamada);
