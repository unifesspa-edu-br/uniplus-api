namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>A lista de conferência lida do cadastro, com os itens na ordem declarada.</summary>
public sealed record ListaDeConferenciaCopiada(Guid Id, string Codigo, string Nome, IReadOnlyList<ItemDaListaCopiado> Itens);
