namespace Unifesspa.UniPlus.Selecao.Application.Commands.AgendaDasBancas;

/// <summary>Os dados da sessão como o pedido os traz, com nulo no que ele não informa. A forma não vem do pedido: é a que a banca declara.</summary>
public sealed record DadosDaSessaoNoPedido(DateTimeOffset? Inicio, DateTimeOffset? Termino, string? Local);
