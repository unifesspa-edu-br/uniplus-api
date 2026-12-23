namespace Unifesspa.UniPlus.Ingresso.Application.Services.Chamadas;

/// <summary>Para qual chamada se quer a lista de convocados.</summary>
public sealed record PedidoDaProposta(Guid ProcessoSeletivoId, Guid FaseId, int Numero);
