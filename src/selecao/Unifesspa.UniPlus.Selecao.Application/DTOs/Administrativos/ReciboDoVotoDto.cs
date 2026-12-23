namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

using System.ComponentModel;

/// <summary>O voto registrado.</summary>
public sealed record ReciboDoVotoDto(
    Guid Id,
    [property: Description("Se este voto era o último esperado e encerrou a votação.")] bool VotacaoEncerrada);
