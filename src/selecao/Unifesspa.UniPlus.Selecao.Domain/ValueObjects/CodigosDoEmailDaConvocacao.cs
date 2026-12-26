namespace Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// Os códigos já pedidos numa convocação. Só o último pode ser digitado; a confirmação vale para o
/// endereço que o recebeu, mesmo que outro código tenha sido pedido depois.
/// </summary>
public sealed class CodigosDoEmailDaConvocacao
{
    private static readonly TimeSpan PeriodoDoLimite = TimeSpan.FromHours(24);

    private readonly ConfirmacaoDoEmailDaBanca[] _pedidos;

    public CodigosDoEmailDaConvocacao(IEnumerable<ConfirmacaoDoEmailDaBanca> pedidos)
    {
        ArgumentNullException.ThrowIfNull(pedidos);
        _pedidos = [.. pedidos.OrderBy(static pedido => pedido.Numero)];
    }

    public ConfirmacaoDoEmailDaBanca? Ultimo => _pedidos.Length == 0 ? null : _pedidos[^1];

    public int ProximoNumero => (Ultimo?.Numero ?? 0) + 1;

    public bool EstaConfirmado(string? endereco) =>
        endereco is not null && _pedidos.Any(pedido => pedido.ConfirmadoEm is not null && pedido.EhDoEndereco(endereco));

    /// <summary>
    /// Quando se aceita o próximo pedido, pelo intervalo entre códigos e pelo limite em 24 horas; nulo quando já se aceita.
    /// </summary>
    public DateTimeOffset? ProximoPedidoAPartirDe(DateTimeOffset agora, TimeSpan intervalo, int limiteEm24Horas)
    {
        DateTimeOffset?[] liberacoes = [Ultimo?.EnviadoEm + intervalo, LiberacaoDoLimite(agora, limiteEm24Horas)];

        return liberacoes.Max() is { } liberacao && liberacao > agora ? liberacao : null;
    }

    private DateTimeOffset? LiberacaoDoLimite(DateTimeOffset agora, int limiteEm24Horas)
    {
        DateTimeOffset[] noPeriodo = [.. _pedidos.Select(static pedido => pedido.EnviadoEm)
            .Where(enviado => enviado > agora - PeriodoDoLimite)
            .Order()];

        return noPeriodo.Length < limiteEm24Horas ? null : noPeriodo[^limiteEm24Horas] + PeriodoDoLimite;
    }
}
