namespace Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Os dados que o pedido de agendar ou de alterar traz da sessão, ainda não conferidos. O período sem um dos extremos é o do pedido
/// que não o informou; o local só com espaços é o mesmo que nenhum. A forma não vem do pedido: é a que a banca declara.
/// </summary>
public sealed class SessaoPedida(JanelaDeTempo periodo, string? local)
{
    public JanelaDeTempo Periodo { get; } = periodo ?? throw new ArgumentNullException(nameof(periodo));
    public string? Local { get; } = string.IsNullOrWhiteSpace(local) ? null : local.Trim();

    /// <summary>O local só muda quando o pedido de alteração traz outro: sem ele, vale o que a sessão tem.</summary>
    public SessaoPedida MantendoOLocal(string? localDaSessao) => Local is null ? new(Periodo, localDaSessao) : this;
}
