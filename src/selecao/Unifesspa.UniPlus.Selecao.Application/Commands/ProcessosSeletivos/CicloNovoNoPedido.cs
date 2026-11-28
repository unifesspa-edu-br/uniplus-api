namespace Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;

/// <summary>
/// Um ciclo novo do resultado preliminar como o pedido de retificação o traz, ainda sem conferência: o lugar pela chave
/// local da fase ou da etapa (exatamente uma das duas), o código do tipo de ato e o código do papel.
/// </summary>
/// <param name="FaseChave">A chave da fase em que o item está.</param>
/// <param name="EtapaChave">A chave da etapa em que o item está.</param>
/// <param name="AtoCodigo">O código do tipo de ato do item.</param>
/// <param name="Papel">O código do papel do item, <c>PRELIMINAR</c> ou <c>DEFINITIVO</c>.</param>
public sealed record CicloNovoNoPedido(string? FaseChave, string? EtapaChave, string? AtoCodigo, string? Papel);
