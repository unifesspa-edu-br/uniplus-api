namespace Unifesspa.UniPlus.Ingresso.API.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Uma pessoa da lista, apontada pelo número da inscrição.</summary>
/// <param name="NumeroInscricao">O número da inscrição enviada no processo.</param>
/// <param name="OfertaCursoId">O curso para o qual é convocada, um dos que escolheu.</param>
/// <param name="ModalidadeCodigo">A modalidade do grupo de vagas, declarada no curso.</param>
/// <param name="Posicao">A posição na lista, a partir de 1.</param>
public sealed record ConvocadoRequest(
    [property: ObrigatorioNoContrato] string? NumeroInscricao,
    [property: ObrigatorioNoContrato] Guid OfertaCursoId,
    [property: ObrigatorioNoContrato] string? ModalidadeCodigo,
    [property: ObrigatorioNoContrato] int Posicao);
