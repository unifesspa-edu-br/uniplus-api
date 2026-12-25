namespace Unifesspa.UniPlus.Configuracao.Contracts;

/// <summary>Uma lista de conferência ativa do cadastro, com os itens na ordem declarada.</summary>
public sealed record ListaDeConferenciaView(Guid Id, string Codigo, string Nome, IReadOnlyList<ItemDaListaDeConferenciaView> Itens);
