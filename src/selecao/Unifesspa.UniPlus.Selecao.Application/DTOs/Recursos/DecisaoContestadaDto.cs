namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;

using System.ComponentModel;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Uma decisão contra a qual a pessoa recorre. Quem recorre devolve a que a lista de recursos apresentou, sem alterar.</summary>
public sealed record DecisaoContestadaDto(
    [property: Description("A fase em que a decisão foi tomada; nula quando a decisão é de uma etapa.")] Guid? TipoFaseOrigemId,
    [property: Description("A etapa em que a decisão foi tomada; nula quando a decisão é da fase.")] Guid? EtapaProcessoId,
    [property: ObrigatorioNoContrato, Description("O tipo da decisão, como CLASSIFICACAO.")] string? TipoDeDecisao,
    [property: Description("A parte da decisão que se contesta; nula quando é a decisão inteira.")] AlvoDoProcedimentoDeRecursoDto? Alvo,
    [property: Description("A chamada em que a decisão foi publicada; nula quando o resultado não é de chamada.")] Guid? ChamadaId);
