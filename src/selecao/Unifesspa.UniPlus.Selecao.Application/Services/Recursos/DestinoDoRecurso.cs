namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

/// <summary>A banca que recebe o recurso e a versão do edital que rege o julgamento.</summary>
internal sealed record DestinoDoRecurso(Guid BancaId, Guid VersaoRegenteId);
