namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

/// <summary>A confirmação registrada.</summary>
/// <param name="ConfirmadaEm">O instante em que a presidência da banca confirmou.</param>
public sealed record ConfirmacaoDaImportacaoDasNotasDto(Guid Id, DateTimeOffset ConfirmadaEm);
