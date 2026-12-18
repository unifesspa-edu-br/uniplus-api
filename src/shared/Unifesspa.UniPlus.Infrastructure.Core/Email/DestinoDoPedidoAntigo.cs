namespace Unifesspa.UniPlus.Infrastructure.Core.Email;

internal enum DestinoDoPedidoDeEmailAntigo { Entregar, AceiteIncerto }

internal static class DestinoDoPedidoAntigo
{
    // Usa a tentativa deixada pela versão anterior, lida na primeira execução da conversão.
    internal static DestinoDoPedidoDeEmailAntigo Decidir(int tentativaAtual) =>
        tentativaAtual > 1 ? DestinoDoPedidoDeEmailAntigo.AceiteIncerto : DestinoDoPedidoDeEmailAntigo.Entregar;
}
